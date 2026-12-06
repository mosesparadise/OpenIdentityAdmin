using IdentityPlatform.AuthServer.Features.Pilot;
using IdentityPlatform.AuthServer.Features.Protocol.Policy;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.AuthServer.Features.Accounts.Login;

/// <summary>Maintains browser-bound pilot login interactions and their durable local sessions.</summary>
/// <example><code>var interaction = await interactions.BoundAsync(http, interactionId);</code></example>
public sealed class LoginInteractions(PlatformDbContext database, UserManager<PlatformUser> users,
    SignInManager<PlatformUser> signIn, PilotEligibility eligibility, DummyPassword dummy, TimeProvider time, LoginInteractionAdmission admission)
{
    public async Task<LoginInteraction?> BoundAsync(HttpContext context, string? id)
    {
        if (!InteractionSecrets.IsIdentifier(id))
        {
            return null;
        }
        var interaction = await database.Set<LoginInteraction>().AsNoTracking().SingleOrDefaultAsync(value => value.Id == id, context.RequestAborted);
        return interaction is not null && !interaction.Consumed && interaction.ExpiresAt > Now &&
            InteractionSecrets.Matches(context.Request.Cookies[PilotProfile.CorrelationPrefix + id], interaction.BrowserDigest)
                ? interaction : null;
    }

    public async Task<LoginInteraction?> FindAsync(string requestTokenId, CancellationToken cancellationToken) =>
        await database.Set<LoginInteraction>().AsNoTracking().SingleOrDefaultAsync(value => value.RequestTokenId == requestTokenId, cancellationToken);

    public Task<LoginInteraction?> CreateAsync(HttpContext context, string tokenId, string requestUri, long nativeExpiry) =>
        admission.CreateAsync(context, tokenId, requestUri, nativeExpiry);

    private const int MaximumUsername = 128, MaximumPassword = 256;
    private const string Verification = "password-verification", Denied = "denied", Anonymous = "anonymous", Created = "session-created";

    /// <summary>Checks credentials before staging a session under the current native account version.</summary>
    /// <example><code>var session = await interactions.CompleteAsync(interaction, username, password, previousSessionId, cancellation);</code></example>
    public async Task<LocalIdentitySession?> CompleteAsync(LoginInteraction interaction, string username, string password, string? previousSessionId, CancellationToken cancellationToken)
    {
        if (interaction.CompletedSessionId is not null || username.Length is < 1 or > MaximumUsername || password.Length is < 1 or > MaximumPassword)
        {
            return null;
        }
        cancellationToken.ThrowIfCancellationRequested();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var user = await users.FindByNameAsync(username);
        if (user is not null)
        {
            await database.Entry(user).ReloadAsync(cancellationToken);
        }
        var eligible = user is not null && database.Entry(user).State != EntityState.Detached &&
            user.NormalizedUserName == users.NormalizeName(username) && await eligibility.UserAsync(user, cancellationToken);
        var verified = false;
        if (eligible)
        {
            verified = (await signIn.CheckPasswordSignInAsync(user!, password, lockoutOnFailure: true)).Succeeded;
        }
        else
        {
            dummy.Verify(password);
        }
        cancellationToken.ThrowIfCancellationRequested();
        if (!verified)
        {
            LoginAudit.Add(database, Verification, Denied, Now, user?.Id, Anonymous);
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return null;
        }
        var session = await CreateSessionAsync(interaction, user!, previousSessionId, cancellationToken);
        if (session is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
        return session;
    }

    /// <summary>Atomically claims the interaction, replaces the prior session and records the successful credential event.</summary>
    private async Task<LocalIdentitySession?> CreateSessionAsync(LoginInteraction interaction, PlatformUser user, string? previousSessionId, CancellationToken cancellationToken)
    {
        var session = new LocalIdentitySession
        {
            Id = InteractionSecrets.Create(),
            UserId = user.Id,
            SecurityStamp = user.SecurityStamp!,
            AuthenticatedAt = Now,
            ExpiresAt = Now + PilotProfile.SessionSeconds
        };
        var completed = await database.Set<LoginInteraction>()
            .Where(value => value.Id == interaction.Id && !value.Consumed && value.CompletedSessionId == null && value.ExpiresAt > Now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.CompletedSessionId, session.Id)
                .SetProperty(value => value.CompletedUserId, session.UserId), cancellationToken);
        if (completed != 1 || !await PilotAccountLock.AcquireAsync(database, user.Id, user.SecurityStamp, cancellationToken))
        {
            return null;
        }
        if (previousSessionId is not null)
        {
            var revoked = await database.Set<LocalIdentitySession>().Where(value => value.Id == previousSessionId && !value.Revoked)
                .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.Revoked, true), cancellationToken);
            if (revoked == 1)
            {
                LoginAudit.SessionReplaced(database, previousSessionId, user.Id, Now);
            }
        }
        database.Add(session);
        LoginAudit.Add(database, Verification, Created, Now, user.Id);
        await database.SaveChangesAsync(cancellationToken);
        return session;
    }

    public async Task<bool> ConsumeAsync(LoginInteraction interaction, LocalIdentitySession session, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var count = await database.Set<LoginInteraction>().Where(value => value.Id == interaction.Id && !value.Consumed &&
            value.ExpiresAt > Now && (value.CompletedSessionId == null ||
                value.CompletedSessionId == session.Id && value.CompletedUserId == session.UserId))
            .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.Consumed, true), cancellationToken);
        if (count != 1)
        {
            return false;
        }
        LoginAudit.Add(database, "authorization-decision", "approved-for-native-processing", Now, session.UserId);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public static string Resume(LoginInteraction interaction) => "/connect/authorize" + QueryString.Create(
        new Dictionary<string, string?> { ["client_id"] = interaction.ClientId, ["request_uri"] = interaction.RequestUri });

    public static CookieOptions CookieOptions() => new()
    {
        Secure = true,
        HttpOnly = true,
        Path = "/",
        SameSite = SameSiteMode.Lax,
        MaxAge = TimeSpan.FromSeconds(PilotProfile.InteractionSeconds)
    };

    private long Now => time.GetUtcNow().ToUnixTimeSeconds();
}
