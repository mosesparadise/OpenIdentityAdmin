using System.Globalization;
using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Core.Features.Identity.Authentication;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Exercises role creation and its audit under the runtime database principal on both supported providers.</summary>
[Collection("administrator-bootstrap")]
public sealed class RoleCreationHttpTests(BootstrapFixture fixture)
{
    private const string First = "Reporting", Second = "Operations", Created = "RoleCreated", Role = "Role", Accepted = "Accepted";
    private const string ProofPath = RoleDirectoryContractJourney.BrowserPath + "/antiforgery/token", Token = "requestToken";
    private const string Id = "id", Name = "name", Expiry = "expiresAt", Seed = "Seed", Padded = "LegacyRole ";
    private const int Capacity = 128, ReservedSlots = 2;

    /// <summary>Confirms a write-only administrator can create an empty role, with its own proof and a single native audit.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_CurrentWriteAuthority_When_CreatingACustomRole_Then_TheRoleIsEmptyAuditedAndRequiresItsOwnProof(string provider)
    {
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider);
        await GovernedRoleReviewEvidence.RequireAsync(test);
        await GovernedRoleDenials.RequireAdmissionAsync(test);
        await GovernedRoleEvidence.RequireChangesAsync(test);
        var account = test.Environment.Issuer.Account;
        await GrantState.SetMembershipsAsync(account, GrantCases.Auditor);
        var proof = await ProofAsync(test);
        using var directory = await test.DirectGetAsync(RoleDirectoryContractJourney.ApiPath);
        Assert.Equal(HttpStatusCode.OK, directory.StatusCode);
        await AccountEditorWire.DeniedAsync(CreateAsync(test, First), HttpStatusCode.Forbidden);
        await AccountEditorWire.DeniedAsync(CreateAsync(test, First, proof), HttpStatusCode.Forbidden);
        await GrantState.SetMembershipsAsync(account, GrantCases.Identity);
        await GrantState.RemoveClaimAsync(account, GrantCases.Identity, RoleDirectoryContractJourney.RoleRead);
        await AccountEditorWire.DeniedAsync(CreateAsync(test, First, await AccountEditorWire.ProofAsync(test)), HttpStatusCode.BadRequest);
        await AccountEditorWire.DeniedAsync(CreateAsync(test, GrantCases.Identity.ToLowerInvariant()), HttpStatusCode.BadRequest);
        await AccountEditorWire.DeniedAsync(test.DirectGetAsync(RoleDirectoryContractJourney.ApiPath), HttpStatusCode.Forbidden);
        using var response = await CreateAsync(test, First, proof);
        await RequireCreatedAsync(test, response, First);
        await AccountEditorWire.DeniedAsync(CreateAsync(test, First.ToLowerInvariant()), HttpStatusCode.Conflict);
        await GrantState.RemoveClaimAsync(account, GrantCases.Identity, RoleDirectoryContractJourney.RoleWrite);
        await AccountEditorWire.DeniedAsync(CreateAsync(test, Second, proof), HttpStatusCode.Forbidden);
        await GovernedRoleDenials.RequireRevokedSessionAsync(test);
    }

    /// <summary>Rolls back failed audit persistence, reserves the last slot once and observes expiry of the original MFA evidence.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_OneRemainingSlot_When_TwoRoleCreatesRace_Then_OnlyOneAuditedRoleCommits(string provider)
    {
        var fault = new AccountEditorAuditFault();
        var grantFault = new AccountEditorAuditFault();
        var deadline = new GovernedRoleDeadline();
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider,
            configureIssuer: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(grantFault, deadline)),
            configureApi: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault)));
        await deadline.RequireRollbackAsync(test);
        await GovernedRoleDenials.RequireConfirmationAsync(test, grantFault);
        await using var scope = test.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        fault.ArmedEvent = Created;
        await AccountEditorWire.DeniedAsync(CreateAsync(test, First), HttpStatusCode.ServiceUnavailable);
        Assert.Equal(1, fault.Fired);
        Assert.False(await database.Roles.AnyAsync(row => row.Name == First, token));
        Assert.False(await database.Set<SecurityAuditIntent>().AnyAsync(row => row.Event == Created, token));
        fault.ArmedEvent = null;
        database.Roles.Add(new IdentityRole(Padded) { NormalizedName = Padded.ToUpperInvariant() });
        var count = await database.Roles.CountAsync(token);
        var names = Enumerable.Range(1, Capacity - count - ReservedSlots).Select(i => Seed + i.ToString(CultureInfo.InvariantCulture));
        database.Roles.AddRange(names.Select(name => new IdentityRole(name) { NormalizedName = name.ToUpperInvariant() }));
        await database.SaveChangesAsync(token);
        await AccountEditorWire.DeniedAsync(CreateAsync(test, Padded.Trim()), HttpStatusCode.Conflict);
        var proof = await ProofAsync(test);
        var results = await Task.WhenAll(CreateAsync(test, First), CreateAsync(test, Second, proof));
        using var direct = results[0];
        using var browser = results[1];
        var winner = Assert.Single(results, result => result.StatusCode == HttpStatusCode.Created);
        await RequireCreatedAsync(test, winner, ReferenceEquals(winner, direct) ? First : Second);
        await UserDirectoryHttpTests.RequireProblemAsync(Assert.Single(results, result => result != winner), HttpStatusCode.Conflict);
        Assert.Equal(Capacity, await database.Roles.CountAsync(token));
        Assert.Equal(1, await database.Set<SecurityAuditIntent>().CountAsync(row => row.Event == Created, token));
        await RequireStaleFactorAsync(test, database, proof);
    }

    /// <summary>Sets verification to the freshness boundary while the original signed credential still works for reads.</summary>
    private static async Task RequireStaleFactorAsync(ApplicationHttpFixture test, PlatformDbContext database, string proof)
    {
        var stale = test.Now.ToUnixTimeSeconds() - AdministratorPolicy.FreshnessSeconds;
        var sessions = database.Set<AdministratorSession>().Where(row => row.PublicId == test.SourceSession);
        Assert.Equal(1, await sessions.ExecuteUpdateAsync(change => change.SetProperty(row => row.PasswordVerifiedAt, stale)
            .SetProperty(row => row.FactorVerifiedAt, stale), TestContext.Current.CancellationToken));
        using var read = await test.DirectGetAsync(RoleDirectoryContractJourney.ApiPath);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        await AccountEditorWire.DeniedAsync(CreateAsync(test, Second), HttpStatusCode.Forbidden);
        await AccountEditorWire.DeniedAsync(CreateAsync(test, Second, proof), HttpStatusCode.Forbidden);
    }

    /// <summary>Uses the bearer or cookie transport with a canonical role name payload.</summary>
    private static Task<HttpResponseMessage> CreateAsync(ApplicationHttpFixture test, string name, string? proof = null) =>
        test.CatalogueAsync(HttpMethod.Post, proof is null ? RoleDirectoryContractJourney.ApiPath : RoleDirectoryContractJourney.BrowserPath,
            JsonSerializer.Serialize(new
            {
                name
            }), direct: proof is null, csrf: proof);

    /// <summary>Obtains role-specific antiforgery proof from the live session.</summary>
    internal static async Task<string> ProofAsync(ApplicationHttpFixture test)
    {
        using var result = await test.Browser.GetAsync(ProofPath, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        using var doc = JsonDocument.Parse(await result.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        return doc.RootElement.GetProperty(Token).GetString()!;
    }

    /// <summary>Confirms the receipt and independently reads native role, membership, claims and audit.</summary>
    private static async Task RequireCreatedAsync(ApplicationHttpFixture test, HttpResponseMessage response, string name)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Null(response.Headers.ETag);
        var token = TestContext.Current.CancellationToken;
        using var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
        var root = doc.RootElement;
        Assert.Equal([Expiry, Id, Name], root.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
        Assert.Equal(name, root.GetProperty(Name).GetString());
        Assert.InRange(root.GetProperty(Expiry).GetDateTimeOffset(), test.Now.AddTicks(1), test.SignedAccessExpiry);
        var id = root.GetProperty(Id).GetString();
        await using var scope = test.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var role = await database.Roles.SingleAsync(row => row.Id == id, token);
        Assert.Equal(name, role.Name);
        Assert.Equal(name.ToUpperInvariant(), role.NormalizedName);
        Assert.False(await database.RoleClaims.AnyAsync(row => row.RoleId == id, token));
        Assert.False(await database.UserRoles.AnyAsync(row => row.RoleId == id, token));
        var audit = await database.Set<SecurityAuditIntent>().SingleAsync(row => row.TargetId == id, token);
        Assert.Equal(Created, audit.Event);
        Assert.Equal(Role, audit.TargetType);
        Assert.Equal(Accepted, audit.Outcome);
        Assert.Equal(test.Environment.Issuer.Account.ActorId, audit.ActorId);
        Assert.NotEqual(Guid.Empty, audit.CorrelationId);
    }
}
