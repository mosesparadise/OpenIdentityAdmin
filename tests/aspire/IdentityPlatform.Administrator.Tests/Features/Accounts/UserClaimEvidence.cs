using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using static IdentityPlatform.Administrator.Tests.Features.Accounts.UserClaimWire;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Proves that an ordinary account's synthetic administrative attributes change only with the authorized audited HTTP operation.</summary>
internal static class UserClaimEvidence
{
    private const string Event = "UserClaimAssigned", Accepted = "Accepted", User = "User";
    private const string LegacyType = "synthetic-preexisting", LegacyValue = "fixture-only", Unlisted = "OutsideCatalogue", Reserved = "email";

    private const string Alias = "identityplatform.user.Department ", Padded = "Support ", Setting = "UserClaims:Catalogue:department:0", Facilities = "Facilities";
    private static readonly (string Type, string Value)[] Hidden = [(LegacyType, LegacyValue), (NativeType, Unlisted), (NativeType, Padded), (Alias, Support)];

    /// <summary>Rolls back a failed audit, races independent bearer and cookie writes, then adds a second value without replacing the first.</summary>
    internal static async Task RequireAsync(ApplicationHttpFixture test, string id, AccountEditorAuditFault fault)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        db.UserClaims.AddRange(Hidden.Select(pair => new IdentityUserClaim<string> { UserId = id, ClaimType = pair.Type, ClaimValue = pair.Value }));
        await db.SaveChangesAsync(token);
        var tag = await ReadAsync(test, id, direct: true);
        Assert.Equal(tag, await ReadAsync(test, id, direct: false));
        var proof = await AccountEditorWire.ProofAsync(test, Suffix);
        await RejectAsync(test, id, tag, proof);
        fault.ArmedEvent = Event;
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Support, tag), HttpStatusCode.ServiceUnavailable);
        Assert.Equal(1, fault.Fired);
        fault.ArmedEvent = null;
        Assert.Equal(tag, await ReadAsync(test, id, direct: true));
        await RequireStoreAsync(test, id);
        var next = await RaceAsync(test, id, tag, proof);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Support, next), HttpStatusCode.Conflict);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Operations, tag, direct: false, proof: proof), HttpStatusCode.PreconditionFailed);
        await RequireStoreAsync(test, id, Support);
        await RequireCatalogueDriftAsync(test, id, next, proof);
        using var added = await SendAsync(test, id, Operations, next, direct: false, proof: proof);
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        await ReadAsync(test, id, true, Operations, Support);
        await RequireStoreAsync(test, id, Operations, Support);
    }

    /// <summary>Requires the server to enforce its catalogue and distinguish dedicated browser proof from all account-editor proofs.</summary>
    private static async Task RejectAsync(ApplicationHttpFixture test, string id, string tag, string proof)
    {
        var other = await AccountEditorWire.ProofAsync(test);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Support, tag, direct: false), HttpStatusCode.BadRequest);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Support, tag, direct: false, proof: other), HttpStatusCode.BadRequest);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Support, direct: false, proof: proof), HttpStatusCode.PreconditionRequired);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Unlisted, tag), HttpStatusCode.BadRequest);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Support, tag, type: Reserved), HttpStatusCode.BadRequest);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Support, tag, false, proof, Unlisted), HttpStatusCode.BadRequest);
        Assert.Equal(tag, await ReadAsync(test, id, direct: false));
    }

    /// <summary>Retires an assigned option, preserving its private native row while rejecting both previously reviewed choices and freshly withdrawn values.</summary>
    private static async Task RequireCatalogueDriftAsync(ApplicationHttpFixture test, string id, string tag, string proof)
    {
        var config = test.Environment.Api!.Services.GetRequiredService<IConfiguration>();
        Assert.Equal(Support, config[Setting]);
        config[Setting] = Facilities;
        try
        {
            var changed = await ReviewAsync(test, id, false, [Facilities, Operations]);
            Assert.NotEqual(tag, changed);
            await AccountEditorWire.DeniedAsync(SendAsync(test, id, Operations, tag, false, proof), HttpStatusCode.PreconditionFailed);
            await AccountEditorWire.DeniedAsync(SendAsync(test, id, Support, changed), HttpStatusCode.BadRequest);
            await RequireStoreAsync(test, id, Support);
        }
        finally { config[Setting] = Support; }
        Assert.Equal(tag, await ReadAsync(test, id, true, Support));
    }

    /// <summary>Runs two real requests against one reviewed version and re-reads the committed winner from the other boundary.</summary>
    private static async Task<string> RaceAsync(ApplicationHttpFixture test, string id, string tag, string proof)
    {
        var pair = await Task.WhenAll(SendAsync(test, id, Support, tag), SendAsync(test, id, Support, tag, false, proof));
        using var direct = pair[0];
        using var browser = pair[1];
        var winner = Assert.Single(pair, r => r.StatusCode == HttpStatusCode.OK);
        await UserDirectoryHttpTests.RequireProblemAsync(Assert.Single(pair, r => r != winner), HttpStatusCode.PreconditionFailed);
        var next = await ReadAsync(test, id, false, Support);
        Assert.NotEqual(tag, next);
        Assert.Equal(next, winner.Headers.ETag!.ToString());
        return next;
    }

    /// <summary>Places a real attribute on the managed flow's signing subject before the issuer creates its principal and consented projection.</summary>
    internal static async Task SeedProtocolSubjectAsync(ApplicationHttpFixture test, string id)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        db.UserClaims.Add(new IdentityUserClaim<string> { UserId = id, ClaimType = NativeType, ClaimValue = Support });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Checks the complete native user-claim set, exact audit provenance and current administrator ineligibility.</summary>
    private static async Task RequireStoreAsync(ApplicationHttpFixture test, string id, params string[] expected)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var rows = await db.UserClaims.AsNoTracking().Where(row => row.UserId == id).ToArrayAsync(token);
        Assert.Equal(expected.Length + Hidden.Length, rows.Length);
        Assert.All(Hidden, pair => Assert.Single(rows, row => row.ClaimType == pair.Type && row.ClaimValue == pair.Value));
        Assert.All(expected, value => Assert.Single(rows, row => row.ClaimType == NativeType && row.ClaimValue == value));
        var audits = await db.Set<SecurityAuditIntent>().AsNoTracking().Where(row => row.Event == Event).ToArrayAsync(token);
        Assert.Equal(expected.Length, audits.Length);
        Assert.All(audits, row =>
        {
            Assert.Equal(test.Environment.Issuer.Account.ActorId, row.ActorId);
            Assert.Equal(id, row.TargetId);
            Assert.Equal(User, row.ActorType);
            Assert.Equal(User, row.TargetType);
            Assert.Equal(Accepted, row.Outcome);
            Assert.NotEqual(Guid.Empty, row.CorrelationId);
        });
        Assert.Null(await AdministratorCurrentAccount.ReadAsync(db, id, test.Environment.Issuer.Account.Journey.Clock, token));
    }
}
