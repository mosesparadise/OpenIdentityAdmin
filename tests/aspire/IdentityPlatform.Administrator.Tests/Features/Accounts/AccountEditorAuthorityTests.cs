using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Administrator.Tests.Fixtures.Governance;
using static IdentityPlatform.Administrator.Tests.Features.Accounts.AccountEditorWire;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Checks live authority, the administrator account boundary and fresh MFA through the real API and BFF.</summary>
[Collection("administrator-bootstrap")]
public sealed class AccountEditorAuthorityTests(BootstrapFixture fixture)
{
    private const string Disable = "/disable", Separator = "/", Confirm = """{"reason":"offboarding","confirmed":true}""";
    private const string Unlock = "/unlock", UnlockBody = """{"confirmed":true}""";
    private const string Write = "users.write";

    /// <summary>Current IdentityAdministrator membership can create; removal of its write grant immediately withdraws editor reads and both mutations.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AReadOnlyOrWithdrawnGrant_When_AnEditorRequestArrives_Then_TheDirectoryAndEditorEnforceTheirOwnPermissions(string provider)
    {
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider);
        var account = test.Environment.Issuer.Account;
        var proof = await ProofAsync(test);
        await GrantState.SetMembershipsAsync(account, GrantCases.Identity);
        using var create = await SendAsync(test, HttpMethod.Post, true, name: Name);
        var profile = await ProfileAsync(test, create, HttpStatusCode.Created, Name, null);
        await DeniedAsync(SendAsync(test, HttpMethod.Get, true, profile.Id, authenticated: false), HttpStatusCode.Unauthorized);
        await DeniedAsync(SendAsync(test, HttpMethod.Post, false, name: Renamed), HttpStatusCode.BadRequest);
        await DeniedAsync(SendAsync(test, HttpMethod.Put, false, profile.Id, Renamed, version: profile.Tag), HttpStatusCode.BadRequest);
        await GrantState.RemoveClaimAsync(account, GrantCases.Identity, UserDirectoryData.ReadGrant);
        var claimTag = await UserClaimWire.ReadAsync(test, profile.Id, direct: true);
        Assert.Equal(claimTag, await UserClaimWire.ReadAsync(test, profile.Id, direct: false));
        await GrantState.AddClaimAsync(account, GrantCases.Identity, GrantCases.ClaimType, UserDirectoryData.ReadGrant);
        var claimProof = await ProofAsync(test, UserClaimWire.Suffix);
        await GrantState.RemoveClaimAsync(account, GrantCases.Identity, Write);
        foreach (var direct in new[] { true, false })
        {
            await DeniedAsync(UserClaimWire.SendAsync(test, profile.Id, direct: direct), HttpStatusCode.Forbidden);
            await DeniedAsync(UserClaimWire.SendAsync(test, profile.Id, UserClaimWire.Support, claimTag, direct, claimProof), HttpStatusCode.Forbidden);
            await DeniedAsync(test.CatalogueAsync(HttpMethod.Get, DeletionWire.Path(profile.Id, direct) + DeletionWire.Review, direct: direct), HttpStatusCode.Forbidden);
            using var directory = await SendAsync(test, HttpMethod.Get, direct);
            Assert.Equal(HttpStatusCode.OK, directory.StatusCode);
            await DeniedAsync(SendAsync(test, HttpMethod.Get, direct, profile.Id), HttpStatusCode.Forbidden);
            await DeniedAsync(SendAsync(test, HttpMethod.Post, direct, name: Renamed, proof: proof), HttpStatusCode.Forbidden);
            await DeniedAsync(SendAsync(test, HttpMethod.Put, direct, profile.Id, Renamed, version: profile.Tag, proof: proof), HttpStatusCode.Forbidden);
        }
        await AccountEditorEvidence.RequireAuditsAsync(test, profile.Id, AccountEditorEvidence.Created);
    }

    /// <summary>Retained credentials and CSRF proof lose write authority at the original proof deadline on both transports.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_RetainedCredentialsAtTheOriginalMfaDeadline_When_AProfileWriteIsSubmitted_Then_SignInIsRequired(string provider)
    {
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider);
        var proof = await ProofAsync(test);
        using var create = await SendAsync(test, HttpMethod.Post, true, name: Name);
        var profile = await ProfileAsync(test, create, HttpStatusCode.Created, Name, null);
        var path = Separator + Uri.EscapeDataString(profile.Id) + Disable;
        using var reviewed = await test.CatalogueAsync(HttpMethod.Get, UserDirectoryData.ApiCollection + path);
        Assert.Equal(HttpStatusCode.OK, reviewed.StatusCode);
        await UnlockBoundaryEvidence.RequireAsync(test);
        var unlockPath = Separator + Uri.EscapeDataString(profile.Id) + Unlock;
        using var unlockRead = await test.CatalogueAsync(HttpMethod.Get, UserDirectoryData.ApiCollection + unlockPath);
        Assert.Equal(HttpStatusCode.OK, unlockRead.StatusCode);
        var deletion = await DeletionWire.ReviewAsync(test, profile.Id, Name, true);
        var deletionProof = await ProofAsync(test, DeletionWire.Review);
        var claimTag = await UserClaimWire.ReadAsync(test, profile.Id, direct: true);
        var claimProof = await ProofAsync(test, UserClaimWire.Suffix);
        test.Environment.Issuer.Account.Journey.Clock.Now = await ApplicationHttpUpdateEvidence.NativeDeadlineAsync(test);
        foreach (var direct in new[] { true, false })
        {
            await DeniedAsync(DeletionWire.DeleteAsync(test, profile.Id, deletion, direct, deletionProof), HttpStatusCode.Unauthorized);
            await DeniedAsync(UserClaimWire.SendAsync(test, profile.Id, UserClaimWire.Support, claimTag, direct, claimProof), HttpStatusCode.Unauthorized);
            await DeniedAsync(test.CatalogueAsync(HttpMethod.Post, (direct ? UserDirectoryData.ApiCollection : UserDirectoryData.BrowserCollection) + unlockPath,
                UnlockBody, unlockRead.Headers.ETag!.ToString(), direct, csrf: proof), HttpStatusCode.Unauthorized);
            await DeniedAsync(test.CatalogueAsync(HttpMethod.Post, (direct ? UserDirectoryData.ApiCollection : UserDirectoryData.BrowserCollection) + path,
                Confirm, reviewed.Headers.ETag!.ToString(), direct, csrf: proof), HttpStatusCode.Unauthorized);
            await DeniedAsync(SendAsync(test, HttpMethod.Post, direct, name: Renamed, proof: proof), HttpStatusCode.Unauthorized);
            await DeniedAsync(SendAsync(test, HttpMethod.Put, direct, profile.Id, Renamed, version: profile.Tag, proof: proof), HttpStatusCode.Unauthorized);
        }
        await AccountEditorEvidence.RequireAuditsAsync(test, profile.Id, AccountEditorEvidence.Created);
    }

    /// <summary>Protects the permanent bootstrap account, another enrolled administrator and a separately created reserve-role member.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_ProtectedTargets_When_EitherTransportRequestsTheirProfile_Then_ReadAndWriteAreRejected(string provider)
    {
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider);
        var account = test.Environment.Issuer.Account;
        var enrolled = await GovernanceAccounts.AddAsync(account, usable: false, platformMember: false);
        var proof = await ProofAsync(test);
        using var create = await SendAsync(test, HttpMethod.Post, true, name: Name);
        var profile = await ProfileAsync(test, create, HttpStatusCode.Created, Name, null);
        var deletion = await DeletionWire.ReviewAsync(test, profile.Id, Name, true);
        var deletionProof = await ProofAsync(test, DeletionWire.Review);
        var claimTag = await UserClaimWire.ReadAsync(test, profile.Id, direct: true);
        var claimProof = await ProofAsync(test, UserClaimWire.Suffix);
        await AccountEditorEvidence.AddReservedRoleAsync(test, profile.Id);
        foreach (var id in new[] { account.ActorId, enrolled, profile.Id })
        {
            foreach (var direct in new[] { true, false })
            {
                await DeniedAsync(test.CatalogueAsync(HttpMethod.Get, DeletionWire.Path(id, direct) + DeletionWire.Review, direct: direct), HttpStatusCode.Conflict);
                await DeniedAsync(DeletionWire.DeleteAsync(test, id, deletion, direct, deletionProof), HttpStatusCode.Conflict);
                await DeniedAsync(UserClaimWire.SendAsync(test, id, direct: direct), HttpStatusCode.Conflict);
                await DeniedAsync(UserClaimWire.SendAsync(test, id, UserClaimWire.Support, claimTag, direct, claimProof), HttpStatusCode.Conflict);
                var lockout = (direct ? UserDirectoryData.ApiCollection : UserDirectoryData.BrowserCollection) + Separator + Uri.EscapeDataString(id) + Unlock;
                await DeniedAsync(test.CatalogueAsync(HttpMethod.Get, lockout, direct: direct), HttpStatusCode.Conflict);
                await DeniedAsync(test.CatalogueAsync(HttpMethod.Post, lockout, UnlockBody, profile.Tag, direct, csrf: proof), HttpStatusCode.Conflict);
                var path = (direct ? UserDirectoryData.ApiCollection : UserDirectoryData.BrowserCollection) + Separator + Uri.EscapeDataString(id) + Disable;
                await DeniedAsync(test.CatalogueAsync(HttpMethod.Get, path, direct: direct), HttpStatusCode.Conflict);
                await DeniedAsync(test.CatalogueAsync(HttpMethod.Post, path, Confirm, profile.Tag, direct, csrf: proof), HttpStatusCode.Conflict);
                await DeniedAsync(SendAsync(test, HttpMethod.Get, direct, id), HttpStatusCode.Conflict);
                await DeniedAsync(SendAsync(test, HttpMethod.Put, direct, id, Renamed, version: profile.Tag, proof: proof), HttpStatusCode.Conflict);
            }
        }
        await AccountEditorEvidence.RequireAuditsAsync(test, profile.Id, AccountEditorEvidence.Created);
    }
}
