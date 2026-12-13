using IdentityPlatform.Core.Features.Identity.Authentication;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Infrastructure.Features.Identity.Journeys;

/// <summary>Records anonymous sign-in rejection without accepting caller-controlled actor, target or outcome data.</summary>
internal sealed class JourneyDenial(IServiceScopeFactory scopes, TimeProvider clock)
{
    private const string Password = "administrator-password", Passkey = "administrator-passkey-login";

    /// <summary>Records a password denial without a claimant.</summary>
    internal Task WriteAsync(CancellationToken token) => RecordAsync(Password, token);

    /// <summary>Never attributes a rejected credential locator to an authenticated administrator.</summary>
    internal Task PasskeyAsync(CancellationToken token) => RecordAsync(Passkey, token);

    /// <summary>Uses a separate clean bounded context; audit failure propagates and cannot produce authentication authority.</summary>
    private async Task RecordAsync(string action, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(AdministratorPolicy.OperationSeconds));
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await using var connection = new CeremonyConnection(database);
        await connection.OpenAsync(deadline.Token);
        await using var transaction = await database.Database.BeginTransactionAsync(deadline.Token);
        const string Anonymous = "anonymous";
        const string Target = "administrator-account";
        const string Denied = "denied";
        database.Add(new SecurityAuditIntent
        {
            Event = action,
            ActorType = Anonymous,
            TargetType = Target,
            Outcome = Denied,
            OccurredAt = clock.GetUtcNow().ToUnixTimeSeconds()
        });
        await database.SaveChangesAsync(deadline.Token);
        await transaction.CommitAsync(deadline.Token);
    }
}
