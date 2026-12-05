using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static IdentityPlatform.Administrator.Tests.Features.Accounts.AccountEditorWire;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Verifies ordinary account mutations against real relational storage, bearer validation and the cookie-backed application.</summary>
[Collection("administrator-bootstrap")]
public sealed class AccountEditorHttpTests(BootstrapFixture fixture)
{
    /// <summary>Creation assigns no credentials or membership, and editing preserves a verified unchanged address but clears verification on replacement.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AnOrdinaryProfile_When_CreatedAndEditedThroughBothTransports_Then_OnlyTheRequestedIdentityFieldsChange(string provider)
    {
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider);
        var proof = await ProofAsync(test);
        using var create = await SendAsync(test, HttpMethod.Post, false, name: Name, email: Email, proof: proof);
        var profile = await ProfileAsync(test, create, HttpStatusCode.Created, Name, Email);
        await AccountEditorLegacy.RequireAsync(test, proof);
        var initial = await AccountEditorEvidence.ReadAsync(test, profile.Id);
        Assert.False(initial.EmailConfirmed);
        Assert.True(initial.IsEnabled);
        await AccountEditorEvidence.ConfirmAsync(test, profile.Id);
        using var read = await SendAsync(test, HttpMethod.Get, true, profile.Id);
        var confirmed = await ProfileAsync(test, read, HttpStatusCode.OK, Name, Email);
        using var rename = await SendAsync(test, HttpMethod.Put, true, profile.Id, Renamed, Email, confirmed.Tag);
        var renamed = await ProfileAsync(test, rename, HttpStatusCode.OK, Renamed, Email);
        Assert.Equal(profile.Id, renamed.Id);
        Assert.NotEqual(confirmed.Tag, renamed.Tag);
        var current = await AccountEditorEvidence.ReadAsync(test, profile.Id);
        Assert.Equal(Renamed, current.UserName);
        Assert.Equal(Email, current.Email);
        Assert.True(current.EmailConfirmed);
        Assert.NotEqual(initial.SecurityStamp, current.SecurityStamp);
        Assert.NotEqual(initial.ConcurrencyStamp, current.ConcurrencyStamp);
        using var change = await SendAsync(test, HttpMethod.Put, false, profile.Id, Renamed, OtherEmail, renamed.Tag, proof);
        var changed = await ProfileAsync(test, change, HttpStatusCode.OK, Renamed, OtherEmail);
        using var reread = await SendAsync(test, HttpMethod.Get, false, changed.Id);
        Assert.Equal(changed, await ProfileAsync(test, reread, HttpStatusCode.OK, Renamed, OtherEmail));
        var final = await AccountEditorEvidence.ReadAsync(test, profile.Id);
        Assert.Equal(OtherEmail, final.Email);
        Assert.False(final.EmailConfirmed);
        Assert.NotEqual(current.SecurityStamp, final.SecurityStamp);
        Assert.NotEqual(current.ConcurrencyStamp, final.ConcurrencyStamp);
        await AccountEditorEvidence.RequireAuditsAsync(test, profile.Id, AccountEditorEvidence.Created, AccountEditorEvidence.Updated, AccountEditorEvidence.Updated);
    }

    /// <summary>Enforces native normalized username uniqueness, no-op rejection and single-winner optimistic concurrency across the two transports.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_TwoEditorsWithTheSameVersion_When_BothSave_Then_ExactlyOneProfileAndAuditAdvance(string provider)
    {
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider);
        using var create = await SendAsync(test, HttpMethod.Post, true, name: Name);
        var profile = await ProfileAsync(test, create, HttpStatusCode.Created, Name, null);
        var proof = await ProofAsync(test);
        const string occupiedName = "Ordinary.Charlie";
        using var other = await SendAsync(test, HttpMethod.Post, true, name: occupiedName, email: Email);
        await ProfileAsync(test, other, HttpStatusCode.Created, occupiedName, Email);
        await DeniedAsync(SendAsync(test, HttpMethod.Put, true, profile.Id, occupiedName.ToUpperInvariant(), version: profile.Tag), HttpStatusCode.Conflict);
        await DeniedAsync(SendAsync(test, HttpMethod.Post, false, name: Name.ToLowerInvariant(), proof: proof), HttpStatusCode.Conflict);
        await DeniedAsync(SendAsync(test, HttpMethod.Put, true, profile.Id, Name, version: profile.Tag), HttpStatusCode.Conflict);
        await DeniedAsync(SendAsync(test, HttpMethod.Put, true, profile.Id, Renamed), HttpStatusCode.PreconditionRequired);
        var writes = await Task.WhenAll(SendAsync(test, HttpMethod.Put, true, profile.Id, Renamed, Email, profile.Tag),
            SendAsync(test, HttpMethod.Put, false, profile.Id, Renamed, OtherEmail, profile.Tag, proof));
        using var first = writes[0];
        using var second = writes[1];
        var winner = Assert.Single(writes, response => response.StatusCode == HttpStatusCode.OK);
        var loser = Assert.Single(writes, response => response.StatusCode == HttpStatusCode.PreconditionFailed);
        var email = ReferenceEquals(first, winner) ? Email : OtherEmail;
        await UserDirectoryHttpTests.RequireProblemAsync(loser, HttpStatusCode.PreconditionFailed);
        var accepted = await ProfileAsync(test, winner, HttpStatusCode.OK, Renamed, email);
        Assert.NotEqual(profile.Tag, accepted.Tag);
        Assert.Equal(profile.Id, accepted.Id);
        var row = await AccountEditorEvidence.ReadAsync(test, profile.Id);
        Assert.Equal(email, row.Email);
        await AccountEditorEvidence.RequireAuditsAsync(test, profile.Id, AccountEditorEvidence.Created, AccountEditorEvidence.Updated);
    }

    /// <summary>A real row-save transaction rolls back the native account or edit whenever its required audit insert fails.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AuditPersistenceFails_When_AccountsAreCreatedOrEdited_Then_TheNativeProfileAndPriorAuditsRemainAtomic(string provider)
    {
        var fault = new AccountEditorAuditFault();
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider,
            configureApi: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault)));
        fault.ArmedEvent = AccountEditorEvidence.Created;
        await DeniedAsync(SendAsync(test, HttpMethod.Post, true, name: Name, email: Email), HttpStatusCode.ServiceUnavailable);
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.False(await db.Users.AnyAsync(row => row.UserName == Name, TestContext.Current.CancellationToken));
        Assert.False(await db.Set<IdentityPlatform.Infrastructure.Features.Identity.Persistence.SecurityAuditIntent>()
            .AnyAsync(row => row.Event == AccountEditorEvidence.Created, TestContext.Current.CancellationToken));
        fault.ArmedEvent = null;
        using var create = await SendAsync(test, HttpMethod.Post, true, name: Name, email: Email);
        var profile = await ProfileAsync(test, create, HttpStatusCode.Created, Name, Email);
        var before = await AccountEditorEvidence.ReadAsync(test, profile.Id);
        fault.ArmedEvent = AccountEditorEvidence.Updated;
        await DeniedAsync(SendAsync(test, HttpMethod.Put, true, profile.Id, Renamed, version: profile.Tag), HttpStatusCode.ServiceUnavailable);
        var after = await AccountEditorEvidence.ReadAsync(test, profile.Id);
        Assert.Equal(before.UserName, after.UserName);
        Assert.Equal(before.Email, after.Email);
        Assert.Equal(before.SecurityStamp, after.SecurityStamp);
        Assert.Equal(before.ConcurrencyStamp, after.ConcurrencyStamp);
        await AccountEditorEvidence.RequireAuditsAsync(test, profile.Id, AccountEditorEvidence.Created);
        Assert.Equal(2, fault.Fired);
    }
}
