using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using static IdentityPlatform.Administrator.Tests.Features.Accounts.MembershipTestWire;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Verifies conditional membership removal through both deployed HTTP boundaries and the native store.</summary>
[Collection("administrator-bootstrap")]
public sealed class MembershipRemovalHttpTests(BootstrapFixture fixture)
{
    private const string Removed = "UserRoleRemoved", Unlinked = "RemovedFromUser";
    private const string Opaque = "../reports/%2F/é", OpaqueName = "Reviewers";
    private const int AuditPair = 2;
    private const string SecondMember = "Other.Member";

    /// <summary>Preserves both users, stamps and history on audit failure and admits only one removal of the exact opaque role.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_ReviewedMemberships_When_RemovalsRaceOrAuditFails_Then_OnlyOneExactRemovalCommits(string provider)
    {
        var fault = new AccountEditorAuditFault();
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider,
            configureApi: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault)));
        var (id, _) = await SeedAsync(test);
        using var create = await AccountEditorWire.SendAsync(test, HttpMethod.Post, true, name: SecondMember);
        var (other, _) = await AccountEditorWire.ProfileAsync(test, create, HttpStatusCode.Created, SecondMember, null);
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        db.Roles.Add(new IdentityRole(OpaqueName) { Id = Opaque, NormalizedName = OpaqueName.ToUpperInvariant() });
        db.UserRoles.AddRange(new IdentityUserRole<string> { RoleId = First, UserId = id }, new IdentityUserRole<string> { RoleId = Opaque, UserId = other });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        using var add = await SendAsync(test, id, Opaque, await ReadAsync(test, id, First));
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        var tag = await ReadAsync(test, id, First, Opaque);
        var before = await StampsAsync(test, id);
        fault.ArmedEvent = Unlinked;
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Opaque, tag, remove: true), HttpStatusCode.ServiceUnavailable);
        Assert.Equal(1, fault.Fired);
        Assert.Equal(before, await StampsAsync(test, id));
        Assert.Equal(tag, await ReadAsync(test, id, First, Opaque));
        Assert.False(await db.Set<SecurityAuditIntent>().AnyAsync(row => row.Event == Removed || row.Event == Unlinked, TestContext.Current.CancellationToken));
        fault.ArmedEvent = null;
        await RemoveOnceAsync(test, id, tag);
        var after = await StampsAsync(test, id);
        Assert.NotEqual(before.Security, after.Security);
        Assert.NotEqual(before.Concurrency, after.Concurrency);
        await ReadAsync(test, other, Opaque);
        await CheckRemovalHistoryAsync(test, db, id);
    }

    /// <summary>Uses independent cookie and bearer requests with one version, then checks an absent edge has no effects.</summary>
    private static async Task RemoveOnceAsync(ApplicationHttpFixture test, string id, string tag)
    {
        var foreignProof = await test.TokenAsync();
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Opaque, tag, browser: true, remove: true), HttpStatusCode.BadRequest);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Opaque, tag, foreignProof, remove: true), HttpStatusCode.BadRequest);
        var proof = await AccountEditorWire.ProofAsync(test);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Opaque, proof: proof, remove: true), HttpStatusCode.PreconditionRequired);
        var pair = await Task.WhenAll(SendAsync(test, id, Opaque, tag, remove: true), SendAsync(test, id, Opaque, tag, proof, remove: true));
        using var bearer = pair[0];
        using var browser = pair[1];
        var success = Assert.Single(pair, response => response.StatusCode == HttpStatusCode.OK);
        await UserDirectoryHttpTests.RequireProblemAsync(Assert.Single(pair, response => response != success), HttpStatusCode.PreconditionFailed);
        var next = await ReadAsync(test, id, First);
        Assert.NotEqual(tag, next);
        Assert.Equal(next, success.Headers.ETag!.ToString());
        using var receipt = JsonDocument.Parse(await success.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal(Legacy, Assert.Single(receipt.RootElement.GetProperty(Roles).EnumerateArray()).GetProperty(Name).GetString());
        var before = await StampsAsync(test, id);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Opaque, next, proof, remove: true), HttpStatusCode.Conflict);
        Assert.Equal(before, await StampsAsync(test, id));
    }

    /// <summary>Checks both original assignment records and the distinct role/user removal pair including its actor and correlation.</summary>
    private static async Task CheckRemovalHistoryAsync(ApplicationHttpFixture test, PlatformDbContext db, string id)
    {
        var token = TestContext.Current.CancellationToken;
        var rows = await db.Set<SecurityAuditIntent>().Where(row => row.Event == Removed || row.Event == Unlinked).ToListAsync(token);
        var user = Assert.Single(rows, row => row.Event == Removed);
        var role = Assert.Single(rows, row => row.Event == Unlinked);
        Assert.Equal((User, id), (user.TargetType, user.TargetId));
        Assert.Equal((Role, Opaque), (role.TargetType, role.TargetId));
        Assert.Equal(test.Environment.Issuer.Account.ActorId, user.ActorId);
        Assert.Equal(user.ActorId, role.ActorId);
        Assert.NotEqual(Guid.Empty, user.CorrelationId);
        Assert.Equal(user.CorrelationId, role.CorrelationId);
        Assert.Equal(AuditPair, await db.Set<SecurityAuditIntent>().CountAsync(row => row.Event == Assigned || row.Event == Related, token));
    }
}
