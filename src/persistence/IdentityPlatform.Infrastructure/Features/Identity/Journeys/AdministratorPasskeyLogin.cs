using System.Text.Json;
using IdentityPlatform.Core.Features.Identity.Authentication;
using IdentityPlatform.Infrastructure.Features.Identity.BrowserCompletion;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace IdentityPlatform.Infrastructure.Features.Identity.Journeys;

/// <summary>Completes verified administrator WebAuthn under the same admission, account and audit ownership as MFA.</summary>
internal sealed class AdministratorPasskeyLogin(PlatformDbContext database, NativeOperation operation, TimeProvider time,
    JourneyLocator locator, CeremonyAdmission admission, CeremonyBudget budget, CeremonyClock clock, AdministratorKeys keys,
    IPasskeyHandler<PlatformUser> handler, UserManager<PlatformUser> users, IssuerContinuationCeremony continuations)
{
    private const string Identifier = "rawId";

    /// <summary>Uses untrusted input only to choose the lock, then verifies the entire assertion against the current key.</summary>
    internal async Task<Receipt?> CompleteAsync(HttpContext context, PasskeyTicket ticket, string credential, IssuerContinuationRequest? request)
    {
        if (!ticket.Current(time) || CredentialId(credential) is not { } id ||
            await locator.PasskeyAsync(id, context.RequestAborted) is not { } subject)
        {
            return null;
        }
        var plan = new CeremonyLockPlan(false, true, [], [subject]);
        await using var transaction = await CeremonyTransaction.OpenAsync(database, operation, plan, context.RequestAborted);
        var row = request is null ? null : await continuations.PendingAsync(transaction, request);
        if (request is not null && row is null)
        {
            return null;
        }
        var account = await CeremonyAccount.LoadAsync(database, transaction, subject);
        if (!account.IsActive || !await budget.OpenAsync(transaction, account) ||
            !await admission.HasSessionCapacityAsync(transaction, subject) ||
            string.IsNullOrEmpty(await users.GetAuthenticatorKeyAsync(account.User)) ||
            await keys.ReadAsync(transaction, account) is not { } binding || ticket.Issued <= binding.After)
        {
            return null;
        }
        var result = await handler.PerformAssertionAsync(new()
        {
            HttpContext = context,
            AssertionState = ticket.State,
            CredentialJson = credential
        });
        if (!result.Succeeded || !result.Passkey.IsUserVerified || result.User.Id != subject ||
            !result.Passkey.CredentialId.AsSpan().SequenceEqual(id) || binding.Fingerprint != PasskeyBinding.Identify(result.Passkey) ||
            !ticket.Current(time) || !clock.Observe(account.Authentication, out var verified))
        {
            return null;
        }
        await keys.AcceptAsync(transaction, account, binding, result.Passkey, ticket);
        return await IssueAsync(transaction, account, ticket, verified, row);
    }

    /// <summary>Records only actual proof times and binds a browser completion to the exact protected assertion.</summary>
    private async Task<Receipt> IssueAsync(CeremonyTransaction transaction, CeremonyAccount account, PasskeyTicket ticket,
        long verified, IssuerContinuation? row)
    {
        if (!clock.Observe(account.Authentication, out var now) || now < verified ||
            !CeremonyBudget.IsAvailable(account.User, account.Authentication, now))
        {
            throw new FactorUnavailableException();
        }
        var session = new AdministratorSession
        {
            PublicId = CeremonySecrets.Create(),
            UserId = account.User.Id,
            AuthenticationMethods = AdministratorPolicy.Passkey,
            SecurityStamp = account.User.SecurityStamp!,
            Generation = account.Authentication.Generation,
            FactorGeneration = account.Enrollment.FactorGeneration,
            FactorVerifiedAt = verified,
            CreatedAt = now,
            LastActivityAt = now,
            ExpiresAt = checked(now + AdministratorPolicy.SessionSeconds)
        };
        database.Add(session);
        string? completion = null;
        if (row is not null)
        {
            row.UserId = session.UserId;
            row.InteractionId = CeremonySecrets.Digest(ticket.State);
            row.InteractionBrowserDigest = row.BrowserDigest;
            completion = continuations.Publish(transaction, row, session);
        }
        await transaction.CommitPasskeyAsync(CeremonyEvent.PasskeyLogin, account, ticket, time, clock);
        return new(session.PublicId, session.UserId, session.ExpiresAt, completion);
    }

    /// <summary>Bounds credential lookup and leaves all cryptographic and WebAuthn parsing decisions to Identity.</summary>
    private static byte[]? CredentialId(string credential)
    {
        try
        {
            using var json = JsonDocument.Parse(credential);
            if (json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty(Identifier, out var item) &&
                item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } text)
            {
                var id = WebEncoders.Base64UrlDecode(text);
                return id.Length is > 0 and <= PasskeyPersistence.MaxCredentialBytes && WebEncoders.Base64UrlEncode(id) == text ? id : null;
            }
        }
        catch (Exception error) when (error is JsonException or FormatException) { return null; }
        return null;
    }

    /// <summary>Contains no key or ticket and cannot authorize cookie signing on its own.</summary>
    internal sealed record Receipt(string SessionId, string UserId, long ExpiresAt, string? Completion);
}
