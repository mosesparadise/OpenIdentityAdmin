using IdentityPlatform.AuthServer.Features.Protocol.ClientAssertions;
using IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.AspNetCore;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.Revocation;

/// <summary>Grant cleanup only to a live managed token issuer with the same credential policy used at issuance.</summary>
internal static class RevocationClient
{
    /// <summary>Revalidate client type and credential under governance, including registered origin for browser requests.</summary>
    internal static async ValueTask<ManagedRegistration?> ReadAsync(ProtocolStorageScope scope, OpenIddictServerTransaction transaction, CancellationToken token)
    {
        var request = transaction.Request!;
        var http = transaction.GetHttpRequest()!;
        if (request.ClientId is not { } client || !ManagedDemand.Candidate(client) ||
            http.Headers.Authorization.Count != 0 && string.IsNullOrEmpty(request.ClientSecret))
        {
            return null;
        }
        var receipt = ManagedAssertionReceipt.Find(transaction);
        if (receipt is not null && !receipt.IsCurrent(transaction))
        {
            return null;
        }
        var registration = await ManagedRegistration.ReadAsync(scope, client, token);
        if (registration?.Profile == ApplicationEditorRules.BrowserProfile)
        {
            return Public(request) && ManagedBrowserCors.Allowed(http, registration) ? registration : null;
        }
        if (http.Headers.Origin.Count != 0)
        {
            return null;
        }
        if (Public(request))
        {
            return registration?.Profile == ApplicationEditorRules.NativeProfile ? registration :
                (await DeviceClientRegistration.ReadLockedAsync(scope, client, token))?.State.Registration;
        }
        var manager = scope.Services.GetRequiredService<IOpenIddictApplicationManager>();
        if (registration is null)
        {
            return await MachineAsync(scope, manager, request, receipt, token);
        }
        if (receipt is not null)
        {
            return receipt.MatchesWeb(transaction, registration) ? registration : null;
        }
        return registration.Profile == ApplicationEditorRules.Profile && request.ClientSecret is { Length: > 0 } secret &&
            await manager.FindByIdAsync(registration.ApplicationId, token) is { } app &&
            await manager.ValidateClientSecretAsync(app, secret, token) ? registration : null;
    }

    /// <summary>Distinguish public identification from either supported confidential proof.</summary>
    private static bool Public(OpenIddictRequest request) => request.ClientSecret is null && request.ClientAssertion is null;

    /// <summary>A machine may surrender an older token after changing scopes. Only its current credential authorizes cleanup.</summary>
    private static async ValueTask<ManagedRegistration?> MachineAsync(ProtocolStorageScope scope, IOpenIddictApplicationManager manager,
        OpenIddictRequest request, ManagedAssertionReceipt? receipt, CancellationToken token)
    {
        var client = request.ClientId!;
        var application = await manager.FindByClientIdAsync(client, token);
        if (application is null || !await ProtocolStorageRows.ReloadAsync(scope, application, token) ||
            await manager.GetIdAsync(application, token) is not { } id)
        {
            return null;
        }
        var policy = await scope.Owner.RunAsync(async current => await scope.Owner.Database.Set<ApplicationPolicy>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.ApplicationId == id, current), token);
        if (policy is null || !MachineGrant.Eligible(policy, id, scope.Owner.Clock))
        {
            return null;
        }
        await ApplicationMutationWriter.RequireMutableAsync(scope, id, client, token);
        var descriptor = new OpenIddictApplicationDescriptor();
        await manager.PopulateAsync(descriptor, application, token);
        return descriptor.ClientId == client &&
            await MachineGrant.AuthenticatedAsync(scope, policy, descriptor, manager, application, request, receipt?.Stored, token)
            ? new(id, client, policy.Revision, policy.CredentialRevision, policy.CredentialExpiresAt, policy.ObservedAt, [], policy.Profile) : null;
    }
}
