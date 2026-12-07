using System.Globalization;
using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Core.Features.Identity.Authentication;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using static IdentityPlatform.Administrator.Tests.Features.Accounts.MembershipTestWire;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Exercises real bearer and cookie membership changes, native atomicity and independently enforced policy.</summary>
[Collection("administrator-bootstrap")]
public sealed class MembershipHttpTests(BootstrapFixture fixture)
{
    private const string Seed = "Capacity", PilotName = "pilot-membership-test";
    private const int Capacity = 64;

    /// <summary>Proves that a strong membership version binds one addition, native role IDs, both audit subjects and a new user version.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_OneMembershipVersion_When_TwoRoleAssignmentsRace_Then_OneNativeEdgeAndItsAuditCommit(string provider)
    {
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider);
        var (id, profileTag) = await SeedAsync(test);
        var before = await StampsAsync(test, id);
        var proof = await AccountEditorWire.ProofAsync(test);
        var tag = await ReadAsync(test, id);
        Assert.NotEqual(profileTag, tag);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, First, profileTag), HttpStatusCode.PreconditionFailed);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, First), HttpStatusCode.PreconditionRequired);
        var results = await Task.WhenAll(SendAsync(test, id, First, tag), SendAsync(test, id, Second, tag, proof));
        using var direct = results[0];
        using var browser = results[1];
        var winner = Assert.Single(results, result => result.StatusCode == HttpStatusCode.OK);
        await UserDirectoryHttpTests.RequireProblemAsync(Assert.Single(results, result => result != winner), HttpStatusCode.PreconditionFailed);
        var role = ReferenceEquals(winner, direct) ? First : Second;
        var next = await ReadAsync(test, id, role);
        Assert.NotEqual(tag, next);
        Assert.Equal(next, winner.Headers.ETag!.ToString());
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, role, next), HttpStatusCode.Conflict);
        var after = await StampsAsync(test, id);
        Assert.NotEqual(before.Security, after.Security);
        Assert.NotEqual(before.Concurrency, after.Concurrency);
        await RequireAuditAsync(test, id, role);
        await RequireClaimsAsync(test, id, role, next);
    }

    /// <summary>Confirms audit failure rolls back the edge and account version and that a full set preserves every prior assignment.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AuditFailureOrCapacity_When_AUserRoleIsAdded_Then_PreviousMembershipsAndVersionsRemainIntact(string provider)
    {
        var fault = new AccountEditorAuditFault();
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider,
            configureApi: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault)));
        var (id, _) = await SeedAsync(test);
        await UserClaimEvidence.RequireAsync(test, id, fault);
        var tag = await ReadAsync(test, id);
        var before = await StampsAsync(test, id);
        var previousFailures = fault.Fired;
        fault.ArmedEvent = Related;
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, First, tag), HttpStatusCode.ServiceUnavailable);
        Assert.Equal(previousFailures + 1, fault.Fired);
        Assert.Equal(before, await StampsAsync(test, id));
        Assert.Equal(tag, await ReadAsync(test, id));
        await using var scope = test.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        Assert.False(await database.Set<SecurityAuditIntent>().AnyAsync(row => row.Event == Assigned || row.Event == Related, token));
        fault.ArmedEvent = null;
        var names = Enumerable.Range(1, Capacity - 1).Select(i => Seed + i.ToString(CultureInfo.InvariantCulture)).ToArray();
        database.Roles.AddRange(names.Select(n => new IdentityRole(n) { Id = n, NormalizedName = n.ToUpperInvariant() }));
        database.UserRoles.AddRange(names.Select(n => new IdentityUserRole<string> { UserId = id, RoleId = n }));
        await database.SaveChangesAsync(token);
        var populated = await ReadAsync(test, id, names);
        Assert.NotEqual(tag, populated);
        using var accepted = await SendAsync(test, id, First, populated, await AccountEditorWire.ProofAsync(test));
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var full = await ReadAsync(test, id, [.. names, First]);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Second, full), HttpStatusCode.Conflict);
        Assert.Equal(full, await ReadAsync(test, id, [.. names, First]));
        using var removed = await SendAsync(test, id, First, full, remove: true);
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.Equal(removed.Headers.ETag!.ToString(), await ReadAsync(test, id, names));
    }

    /// <summary>Checks the role/user boundaries, live factor freshness and exact grant independently of directory access.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_ProtectedSubjectsOrWithdrawnAuthority_When_MembershipsAreRequested_Then_TheNativeSetIsPreserved(string provider)
    {
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider);
        var account = test.Environment.Issuer.Account;
        var (id, _) = await SeedAsync(test);
        var tag = await ReadAsync(test, id);
        await using var scope = test.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var reserved = await database.Roles.Where(row => row.Name == GrantCases.Identity).Select(row => row.Id).SingleAsync(token);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, reserved, tag), HttpStatusCode.Conflict);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, reserved, tag, remove: true), HttpStatusCode.Conflict);
        await AccountEditorWire.DeniedAsync(SendAsync(test, account.ActorId), HttpStatusCode.Conflict);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, PilotName, tag), HttpStatusCode.NotFound);
        var proof = await AccountEditorWire.ProofAsync(test);
        await RequireLegacyAsync(test, database);
        await RequirePilotAsync(test, database, proof);
        await GrantState.SetMembershipsAsync(account, GrantCases.Auditor);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id), HttpStatusCode.Forbidden);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, First, tag, proof), HttpStatusCode.Forbidden);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, First, tag, proof, remove: true), HttpStatusCode.Forbidden);
        await GrantState.SetMembershipsAsync(account, GrantCases.Identity);
        var claimTag = await UserClaimWire.ReadAsync(test, id, direct: true);
        var claimProof = await AccountEditorWire.ProofAsync(test, UserClaimWire.Suffix);
        var stale = test.Now.ToUnixTimeSeconds() - AdministratorPolicy.FreshnessSeconds;
        await database.Set<AdministratorSession>().Where(row => row.PublicId == test.SourceSession)
            .ExecuteUpdateAsync(change => change.SetProperty(row => row.PasswordVerifiedAt, stale).SetProperty(row => row.FactorVerifiedAt, stale), token);
        Assert.Equal(tag, await ReadAsync(test, id));
        foreach (var direct in new[] { true, false })
        {
            await AccountEditorWire.DeniedAsync(UserClaimWire.SendAsync(test, id, UserClaimWire.Support, claimTag, direct, claimProof), HttpStatusCode.Forbidden);
        }
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, First, tag, proof), HttpStatusCode.Forbidden);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, First, tag, proof, remove: true), HttpStatusCode.Forbidden);
    }

    /// <summary>A legacy username outside the native validator alphabet is a consistent target-state conflict.</summary>
    private static async Task RequireLegacyAsync(ApplicationHttpFixture test, PlatformDbContext database)
    {
        const string legacy = "Historical User", initial = "Historical.User";
        using var create = await AccountEditorWire.SendAsync(test, HttpMethod.Post, true, name: initial);
        var (id, _) = await AccountEditorWire.ProfileAsync(test, create, HttpStatusCode.Created, initial, null);
        await database.Users.Where(row => row.Id == id).ExecuteUpdateAsync(change => change.SetProperty(row => row.UserName, legacy)
            .SetProperty(row => row.NormalizedUserName, legacy.ToUpperInvariant()), TestContext.Current.CancellationToken);
        var tag = await ReadAsync(test, id);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, First, tag), HttpStatusCode.Conflict);
        Assert.Equal(tag, await ReadAsync(test, id));
    }

    /// <summary>The manifest-bound pilot rejects both reads and writes while the actor is still fresh and authorized.</summary>
    private static async Task RequirePilotAsync(ApplicationHttpFixture test, PlatformDbContext database, string proof)
    {
        using var create = await AccountEditorWire.SendAsync(test, HttpMethod.Post, true, name: AccountEditorWire.Renamed);
        var (id, _) = await AccountEditorWire.ProfileAsync(test, create, HttpStatusCode.Created, AccountEditorWire.Renamed, null);
        var tag = await ReadAsync(test, id);
        var manifest = new PilotManifest { UserId = id, ApplicationId = PilotName, ScopeId = PilotName, UserName = AccountEditorWire.Renamed, RedirectUri = ApplicationMutationFixture.Redirect };
        var existing = await database.Set<PilotManifest>().FindAsync([manifest.Id], TestContext.Current.CancellationToken);
        if (existing is null)
        {
            database.Add(manifest);
        }
        else
        {
            existing.UserId = id;
        }
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id), HttpStatusCode.Conflict);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, First, tag, proof), HttpStatusCode.Conflict);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, First, tag, proof, remove: true), HttpStatusCode.Conflict);
    }

    /// <summary>Ordinary role claims survive; permission-claim aliases make the membership unavailable for reads and writes.</summary>
    private static async Task RequireClaimsAsync(ApplicationHttpFixture test, string id, string assigned, string tag)
    {
        const string Unlock = "/unlock", Separator = "/";
        const string ordinary = "department", value = "Reports", alias = " IdentityPlatform.Permission ";
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        db.RoleClaims.Add(new IdentityRoleClaim<string> { RoleId = assigned, ClaimType = ordinary, ClaimValue = value });
        await db.SaveChangesAsync(token);
        Assert.Equal(tag, await ReadAsync(test, id, assigned));
        db.RoleClaims.Add(new IdentityRoleClaim<string> { RoleId = assigned, ClaimType = alias, ClaimValue = value });
        await db.SaveChangesAsync(token);
        var before = await StampsAsync(test, id);
        await AccountEditorWire.DeniedAsync(test.CatalogueAsync(HttpMethod.Get, UserDirectoryData.ApiCollection + Separator + Uri.EscapeDataString(id) + Unlock), HttpStatusCode.Conflict);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id), HttpStatusCode.ServiceUnavailable);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, assigned == First ? Second : First, tag), HttpStatusCode.ServiceUnavailable);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, assigned == First ? Second : First, tag, remove: true), HttpStatusCode.ServiceUnavailable);
        Assert.Equal(before, await StampsAsync(test, id));
        Assert.Equal(1, await db.UserRoles.CountAsync(row => row.UserId == id, token));
        Assert.Equal(1, await db.Set<SecurityAuditIntent>().CountAsync(row => row.Event == Assigned, token));
    }

    /// <summary>Checks correlated, identity-only audit records and the exact native membership after the concurrent calls.</summary>
    private static async Task RequireAuditAsync(ApplicationHttpFixture test, string id, string role)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        Assert.Equal(role, await db.UserRoles.Where(row => row.UserId == id).Select(row => row.RoleId).SingleAsync(token));
        var audit = await db.Set<SecurityAuditIntent>().SingleAsync(row => row.Event == Assigned && row.TargetId == id, token);
        var related = await db.Set<SecurityAuditIntent>().SingleAsync(row => row.Event == Related && row.TargetId == role, token);
        Assert.Equal(User, audit.TargetType);
        Assert.Equal(Role, related.TargetType);
        Assert.Equal(test.Environment.Issuer.Account.ActorId, audit.ActorId);
        Assert.Equal(audit.ActorId, related.ActorId);
        Assert.Equal(audit.CorrelationId, related.CorrelationId);
        Assert.NotEqual(Guid.Empty, audit.CorrelationId);
    }
}
