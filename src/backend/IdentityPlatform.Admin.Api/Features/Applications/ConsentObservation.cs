using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Admin.Api.Features.Applications;

/// <summary>Holds only one transaction's exact application, current decision and resolved target population.</summary>
internal sealed record ConsentObservation(ApplicationPolicy Client, ApplicationConsentPolicy Policy, ApplicationDetails Details,
    string[] Scopes, string Registration, ConsentDecision? Stored, ApprovedAccount[] Accounts)
{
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
        var scopes = snapshot.Scopes!.ToArray();
        var native = await db.Set<OpenIddictEntityFrameworkCoreApplication>().AsNoTracking().Where(row => row.Id == id)
            .Select(row => row.ConcurrencyToken).SingleAsync(token);
        var binding = FactorBinding.Digest(new
        {
            id,
            details.ClientId,
            details.Profile,
            details.RedirectUris,
            details.Credential,
            client.CredentialRevision,
            scopes,
            native
        });
        var accounts = await ResolveAsync(db, request.Change, clock, token);
        return new(client, policy, details, scopes, binding, stored, accounts);
    }

    /// <summary>Resolve opaque identifiers only, preserving account and factor generation evidence without publishing stamps.</summary>
    private static async Task<ApprovedAccount[]> ResolveAsync(PlatformDbContext db, ConsentChange? input, TimeProvider clock, CancellationToken token)
    {
        var result = new List<ApprovedAccount>();
        foreach (var subject in input?.Subjects ?? [])
        {
            var account = await AdministratorCurrentAccount.ReadAsync(db, subject, clock, token)
                ?? throw new ApplicationHttpRejected(StatusCodes.Status409Conflict);
            result.Add(new(subject, FactorBinding.Digest(new
            {
                subject,
                account
            })));
        }
        return result.ToArray();
    }

    /// <summary>Only a withdrawal can proceed with an expired, disabled or extended registration.</summary>
    internal void RequireEligible(string mode, TimeProvider clock)
    {
        if (mode != ConsentRules.Explicit && (!Client.Enabled || Scopes.Length != 0 || Details.RedirectUris.Count == 0 ||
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
        if (change.Mode == ConsentRules.Explicit && Policy.Mode == ConsentRules.Explicit)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status409Conflict);
        }
        return FactorBinding.Digest(new
        {
            actor.Subject,
            actor.Session,
            verified,
            Version,
            PolicyVersion,
            Registration,
            Accounts,
            change.Mode,
            change.InventoryVerified,
            change.Reason,
            Previous = Policy.Fingerprint()
        });
    }

    /// <summary>Disclose only the current identifiers, safe client metadata and the resolved population of this preview.</summary>
    internal ConsentReview View(ConsentChange? preview, string review, DateTimeOffset expiry) =>
        new(Details with
        {
            ExpiresAt = expiry
        }, Scopes, Policy.Mode, PolicyVersion, Stored?.Accounts.Select(account => account.Id).ToArray() ?? [],
            Policy.Mode == ConsentRules.Explicit || Stored?.RegistrationRevision == Client.Revision && Stored.Registration == Registration,
            preview?.Mode ?? string.Empty, preview is null ? [] : Accounts.Select(account => account.Id).ToArray(), review, expiry);
}

/// <summary>Captures validated request framing and the original strong registration precondition.</summary>
internal sealed record ConsentRequest(string Id, string? Version, ConsentChange? Change);
