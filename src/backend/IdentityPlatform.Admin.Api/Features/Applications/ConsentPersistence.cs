using System.Text.Json;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Admin.Api.Features.Applications;

/// <summary>Publishes a new policy only with its matching application revision and independently verified audit.</summary>
internal static class ConsentPersistence
{
    private const string Actor = "User", Target = "Application", Accepted = "Accepted";
    private const string ApprovedOffline = "ApplicationOfflineApproved", EndedOffline = "ApplicationOfflineWithdrawn";
    private const string Withdrawn = "ApplicationConsentWithdrawn", Trusted = "ApplicationFirstPartyDesignated", External = "ApplicationExternalPreapproved";

    /// <summary>Replace the complete set. Never copy previously authorized subjects into a new decision implicitly.</summary>
    internal static async Task<ConsentObservation> ApplyAsync(PlatformDbContext db, ConsentObservation state, ConsentRequest request,
        string actor, TimeProvider clock, CancellationToken token)
    {
        var input = request.Change!;
        var client = state.Client;
        var policy = state.Policy;
        db.Attach(client);
        db.Attach(policy);
        client.Revision = checked(client.Revision + 1);
        client.ObservedAt = Math.Max(client.ObservedAt, clock.GetUtcNow().ToUnixTimeSeconds());
        var audit = CreateAudit(input.Mode, client, actor, state.Stored?.Offline == true);
        var offline = input.Mode == ConsentRules.Offline;
        policy.Mode = offline ? ConsentRules.Explicit : input.Mode;
        policy.Revision = checked(policy.Revision + 1);
        db.Attach(state.Offline);
        state.Offline.Mode = offline ? ApplicationOfflinePolicy.Enabled : ApplicationOfflinePolicy.Disabled;
        state.Offline.Revision = offline ? policy.Revision : 1;
        policy.Decision = JsonSerializer.Serialize(new ConsentDecision(audit.Id, client.Revision, client.CredentialRevision,
            state.Registration, state.Accounts, await ConsentSuspension.SequenceAsync(db, token), offline));
        var detail = new ApplicationConsentAudit
        {
            AuditId = audit.Id,
            Reason = ApplicationLifecycleRules.Reason(new(input.Reason, true))!.Value,
            Revision = policy.Revision,
            Digest = policy.Fingerprint()
        };
        var expected = FactorBinding.Digest(new
        {
            client,
            policy,
            audit,
            detail
        });
        db.AddRange(audit, detail);
        await db.SaveChangesAsync(token);
        var actual = await ConsentObservation.ReadAsync(db, request, state.Details.ExpiresAt, clock, token);
        await VerifyAsync(db, actual, audit.Id, expected, token);
        if (actual.LatestRevocation != state.LatestRevocation || actual.Registration != state.Registration || !actual.Accounts.SequenceEqual(state.Accounts))
        {
            throw new InvalidDataException();
        }
        return actual;
    }

    /// <summary>Only stable event and identity references enter the general security log.</summary>
    private static SecurityAuditIntent CreateAudit(string mode, ApplicationPolicy client, string actor, bool previousOffline) => new()
    {
        Event = mode switch
        {
            ConsentRules.FirstParty => Trusted,
            ConsentRules.External => External,
            ConsentRules.Offline => ApprovedOffline,
            ConsentRules.Explicit => previousOffline ? EndedOffline : Withdrawn,
            _ => throw new InvalidDataException()
        },
        ActorType = Actor,
        ActorId = actor,
        TargetType = Target,
        TargetId = client.ApplicationId,
        Outcome = Accepted,
        OccurredAt = client.ObservedAt
    };

    /// <summary>Use fresh database reads to reject missing or substituted security and decision evidence after all save callbacks.</summary>
    private static async Task VerifyAsync(PlatformDbContext db, ConsentObservation actual, Guid id, string expected, CancellationToken token)
    {
        var audit = await db.Set<SecurityAuditIntent>().AsNoTracking().SingleAsync(row => row.Id == id, token);
        var detail = await db.Set<ApplicationConsentAudit>().AsNoTracking().SingleAsync(row => row.AuditId == id, token);
        if (expected != FactorBinding.Digest(new
        {
            client = actual.Client,
            policy = actual.Policy,
            audit,
            detail
        }))
        {
            throw new InvalidDataException();
        }
    }
}
