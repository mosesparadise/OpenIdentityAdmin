using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Sessions;

namespace IdentityPlatform.Admin.Bff.Features.Applications;

/// <summary>Retains one authenticated generation and protected credential without keeping a Sessions scope open across HTTP.</summary>
internal sealed class ApplicationBrowserState(BrowserSessionRead session, BrowserAccessCredential access, BrowserRequestBinding binding)
{
    internal BrowserAccessCredential Access => access;
    internal BrowserRequestBinding Binding => binding;

    /// <summary>Disposes the actual read scope before returning; generation and credential come from one joined durable observation.</summary>
    internal static Task<ApplicationBrowserState?> ReadAsync(HttpContext http, TimeProvider clock, bool catalogue = false) =>
        ReadAsync(http, clock, catalogue ? BrowserMutationPurpose.Catalogue : BrowserMutationPurpose.Applications);

    /// <summary>Derives the selected native binding and server credential from the same durable ticket observation.</summary>
    internal static async Task<ApplicationBrowserState?> ReadAsync(HttpContext http, TimeProvider clock, BrowserMutationPurpose purpose)
    {
        await using var scope = http.RequestServices.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var session = await scope.ServiceProvider.GetRequiredService<BrowserSessionReader>().ReadAsync(http);
        var now = clock.GetUtcNow();
        var access = session?.Access(scope.ServiceProvider.GetRequiredService<SessionTicketCodec>(), now);
        var binding = purpose switch
        {
            BrowserMutationPurpose.Applications => session?.ApplicationBinding(now),
            BrowserMutationPurpose.Catalogue => session?.CatalogueBinding(now),
            BrowserMutationPurpose.Grants => session?.GrantBinding(now),
            BrowserMutationPurpose.Roles => session?.RoleBinding(now),
            BrowserMutationPurpose.RolePermissions => session?.RolePermissionBinding(now),
            BrowserMutationPurpose.UserClaims => session?.UserClaimBinding(now),
            BrowserMutationPurpose.UserDeletion => session?.UserDeletionBinding(now),
            BrowserMutationPurpose.Users => session?.UserBinding(now),
            _ => throw new ArgumentOutOfRangeException(nameof(purpose))
        };
        return session is not null && access is not null && binding is not null ? new(session, access, binding) : null;
    }

    /// <summary>Rechecks original deadlines without renewing authority or consulting disposed services.</summary>
    internal DateTimeOffset? Expiry(DateTimeOffset now) => session.Status(now) is { Authenticated: true, ExpiresAt: { } expiry } && access.ExpiresAt > now
        ? (expiry < access.ExpiresAt ? expiry : access.ExpiresAt) : null;

    /// <summary>Suppresses publication on a changed generation or credential; this cannot roll back an already admitted remote mutation.</summary>
    internal bool Same(ApplicationBrowserState current) => binding.AdditionalData == current.Binding.AdditionalData && access.Value == current.Access.Value;
}

/// <summary>Chooses an independent native antiforgery purpose for each browser mutation family.</summary>
internal enum BrowserMutationPurpose
{
    Applications, Catalogue, Users, Grants, Roles, UserClaims, RolePermissions, UserDeletion
}
