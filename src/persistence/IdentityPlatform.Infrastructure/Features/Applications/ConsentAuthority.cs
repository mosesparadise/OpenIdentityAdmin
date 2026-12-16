using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Infrastructure.Features.Applications;

/// <summary>Ephemeral evidence of a reviewed web registration. No subject list enters the request cache, claims or browser.</summary>
internal sealed class ConsentAuthority(string mode, string fingerprint, ConsentDecision decision)
{
    internal string Mode => mode;
    internal string Fingerprint => fingerprint;

    /// <summary>Reproduce the exact management observation using the native concurrency token without reading the client secret.</summary>
    internal static async Task<string> RegistrationAsync(DbContext db, ApplicationPolicy client, string clientId,
        string[] redirects, string[] scopes, CancellationToken token)
    {
        var id = client.ApplicationId;
        var native = await db.Set<OpenIddictEntityFrameworkCoreApplication>().AsNoTracking().Where(row => row.Id == id)
            .Select(row => row.ConcurrencyToken).SingleAsync(token);
        var credential = new ApplicationCredentialMetadata(DateTimeOffset.FromUnixTimeSeconds(client.CredentialIssuedAt!.Value),
            DateTimeOffset.FromUnixTimeSeconds(client.CredentialExpiresAt!.Value));
        return FactorBinding.Digest(new
        {
            id,
            ClientId = clientId,
            client.Profile,
            RedirectUris = redirects,
            Credential = credential,
            client.CredentialRevision,
            scopes,
            native
        });
    }

    /// <summary>Keep approvals specific to the immutable subject, security stamp, factor and authentication generations.</summary>
    internal static ApprovedAccount Bind(string subject, AdministratorCurrentBinding account) =>
        new(subject, FactorBinding.Digest(new
        {
            subject,
            account
        }));

    /// <summary>Fail closed on missing, historical, revoked or substituted decisions. Preserve the explicit path for extended scopes.</summary>
    internal static ValueTask<ManagedRegistrationState?> AttachAsync(ProtocolStorageScope scope, ApplicationPolicy client,
        ManagedRegistrationState state, CancellationToken token) => scope.Owner.RunAsync<ManagedRegistrationState?>(async current =>
    {
        var db = scope.Owner.Database;
        var registration = state.Registration;
        var policy = await db.Set<ApplicationConsentPolicy>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.ApplicationId == registration.ApplicationId, current);
        if (policy?.ApplicationId != registration.ApplicationId)
        {
            return null;
        }
        var stored = await policy.ReadAsync(db, current);
        await ApplicationOfflinePolicy.ReadAsync(db, policy, stored, current);
        if (policy.Mode == ConsentRules.Explicit)
        {
            if (stored?.Offline != true)
            {
                return state;
            }
            var prefix = OpenIddictConstants.Permissions.Prefixes.Scope;
            var scopes = state.Permissions.Where(value => value.StartsWith(prefix, StringComparison.Ordinal))
                .Select(value => value[prefix.Length..]).Order(StringComparer.Ordinal).ToArray();
            var enabled = registration.Revision == stored.RegistrationRevision && registration.CredentialRevision == stored.CredentialRevision &&
                state.Permissions.Contains(OpenIddictConstants.Permissions.GrantTypes.RefreshToken) &&
                stored.Registration == await RegistrationAsync(db, client, registration.ClientId, registration.Redirects, scopes, current);
            return state with
            {
                Registration = registration with
                {
                    Offline = enabled
                }
            };
        }
        if (!state.IsOpenId || stored is not { ApprovedAtRevision: > 0 } ||
            stored.RegistrationRevision != registration.Revision || stored.CredentialRevision != registration.CredentialRevision ||
            registration.Redirects.Length == 0 || !registration.Redirects.All(ApplicationEditorRules.IsRedirect) ||
            stored.ApprovedAtRevision > await ConsentSuspension.SequenceAsync(db, current) ||
            stored.Registration != await RegistrationAsync(db, client, registration.ClientId, registration.Redirects, [], current))
        {
            return null;
        }
        return state with
        {
            Registration = registration with
            {
                Consent = new ConsentAuthority(policy.Mode, policy.Fingerprint(), stored)
            }
        };
    }, token);

    /// <summary>Require the authenticated account's exact current approval after MFA, including forced reviews and every use of the grant.</summary>
    internal async Task<bool> AllowsAsync(DbContext db, ManagedLoginInteraction row, CancellationToken token)
    {
        if (row is not
            {
                UserId: { } subject, SecurityStamp: { } stamp, AuthenticationGeneration: { } generation,
                FactorGeneration: { } factor, EnrollmentRevision: { } enrollment, MfaVerifiedAt: not null, DeviceEntryId: null, ConsentAuthorizationId: null
            } ||
            !await ConsentSuspension.AllowsAsync(db, subject, decision.ApprovedAtRevision, token))
        {
            return false;
        }
        return mode == ConsentRules.FirstParty || mode == ConsentRules.External &&
            decision.Accounts.Contains(Bind(subject, new(stamp, generation, factor, enrollment)));
    }
}
