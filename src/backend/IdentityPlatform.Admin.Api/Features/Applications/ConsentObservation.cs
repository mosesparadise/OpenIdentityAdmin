using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Admin.Api.Features.Applications;

/// <summary>Holds only one transaction's exact application, current decision and resolved target population.</summary>
internal sealed record ConsentObservation(ApplicationPolicy Client, ApplicationConsentPolicy Policy, ApplicationDetails Details,
    string[] Scopes, string Registration, ConsentDecision? Stored, ApprovedAccount[] Accounts, long LatestRevocation, ApplicationOfflinePolicy Offline)
{
    private string Mode => Stored?.Offline == true ? ConsentRules.Offline : Policy.Mode;
    internal string Version => ApplicationVersion.Create(Client.ApplicationId, Client.Revision);
    private string PolicyVersion => ApplicationVersion.Create(Client.ApplicationId, Policy.Revision);

    /// <summary>Resolve the supported native registration and decision independently of issuer readiness so withdrawal remains possible.</summary>
    internal static async Task<ConsentObservation> ReadAsync(PlatformDbContext db, ConsentRequest request,
        DateTimeOffset expiry, TimeProvider clock, CancellationToken token)
    {
        var id = request.Id;
        var snapshot = await ApplicationDetailsReader.ReadStateAsync(db, id, expiry, token);
        var details = snapshot.Details ?? throw new ApplicationHttpRejected(StatusCodes.Status404NotFound);
        if (!details.Editable || !ApplicationConsentPolicy.AppliesTo(details.Profile) || details.Credential is null)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status409Conflict);
        }
        var client = await db.Set<ApplicationPolicy>().AsNoTracking().SingleAsync(row => row.ApplicationId == id, token);
        var policy = await db.Set<ApplicationConsentPolicy>().AsNoTracking().SingleAsync(row => row.ApplicationId == id, token);
        if (policy.ApplicationId != id || client.ApplicationId != id || !ApplicationVersion.Matches(snapshot.Version, id, client.Revision))
        {
            throw new InvalidDataException();
        }
        var stored = await policy.ReadAsync(db, token);
        if (snapshot.Refresh != (stored?.Offline == true))
        {
            throw new InvalidDataException();
        }
        var scopes = snapshot.Scopes!.ToArray();
        var binding = await ConsentAuthority.RegistrationAsync(db, client, details.ClientId!, details.RedirectUris.ToArray(), scopes, token);
        var latest = await ConsentSuspension.LatestAsync(db, token);
        var accounts = await ResolveAsync(db, request.Change, clock, token);
        return new(client, policy, details, scopes, binding, stored, accounts, latest, await ApplicationOfflinePolicy.ReadAsync(db, policy, stored, token));
    }

    /// <summary>Resolve opaque identifiers only, preserving account and factor generation evidence without publishing stamps.</summary>
    private static async Task<ApprovedAccount[]> ResolveAsync(PlatformDbContext db, ConsentChange? input, TimeProvider clock, CancellationToken token)
    {
        var result = new List<ApprovedAccount>();
        foreach (var subject in input?.Subjects ?? [])
        {
            var account = await AdministratorCurrentAccount.ReadAsync(db, subject, clock, token)
                ?? throw new ApplicationHttpRejected(StatusCodes.Status409Conflict);
            result.Add(ConsentAuthority.Bind(subject, account));
        }
        return result.ToArray();
    }

    /// <summary>Only a withdrawal can proceed with an expired, disabled or extended registration.</summary>
    internal void RequireEligible(string mode, TimeProvider clock)
    {
        if (mode != ConsentRules.Explicit && (!Client.Enabled || mode != ConsentRules.Offline && Scopes.Length != 0 || Details.RedirectUris.Count == 0 ||
            !Details.RedirectUris.All(ApplicationEditorRules.IsRedirect) || Details.Credential!.ExpiresAt <= clock.GetUtcNow() ||
            Client.ObservedAt > clock.GetUtcNow().ToUnixTimeSeconds()))
        {
            throw new ApplicationHttpRejected(StatusCodes.Status409Conflict);
        }
    }

    /// <summary>Binds the confirmation to the actor, session, original versions, inventory attestation and resolved subjects.</summary>
    internal string Review(ConsentRequest request, ApiIdentity actor, long verified)
    {
        if (request.Change is not { } change)
        {
            return string.Empty;
        }
        if (Version != request.Version || PolicyVersion != change.PolicyVersion)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status412PreconditionFailed);
        }
        if (!request.AccessPolicy && Mode == ConsentRules.Offline || change.Mode == ConsentRules.Explicit && Mode == ConsentRules.Explicit ||
            change.Mode == ConsentRules.Offline && Policy.Mode != ConsentRules.Explicit ||
            Mode == ConsentRules.Offline && change.Mode is not (ConsentRules.Explicit or ConsentRules.Offline))
        {
            throw new ApplicationHttpRejected(StatusCodes.Status409Conflict);
        }
        return FactorBinding.Digest(new
        {
            request.AccessPolicy,
            actor.Subject,
            actor.Session,
            verified,
            Version,
            PolicyVersion,
            Registration,
            Accounts,
            LatestRevocation,
            change.Mode,
            change.InventoryVerified,
            change.Reason,
            Previous = Policy.Fingerprint()
        });
    }

    /// <summary>Disclose only the current identifiers, safe client metadata and the resolved population of this preview.</summary>
    internal ConsentReview View(ConsentChange? preview, string review, DateTimeOffset expiry, bool accessPolicy) =>
        new(Details with
        {
            ExpiresAt = expiry
        }, Scopes, accessPolicy ? Mode : Policy.Mode, PolicyVersion, Stored?.Accounts.Select(account => account.Id).ToArray() ?? [],
            !accessPolicy && Policy.Mode == ConsentRules.Explicit || Mode == ConsentRules.Explicit || Stored is { ApprovedAtRevision: > 0 } && Stored.RegistrationRevision == Client.Revision && Stored.Registration == Registration,
            preview?.Mode ?? string.Empty, preview is null ? [] : Accounts.Select(account => account.Id).ToArray(), review, expiry);
}

/// <summary>Captures validated request framing and the original strong registration precondition.</summary>
internal sealed record ConsentRequest(string Id, string? Version, ConsentChange? Change, bool AccessPolicy);
