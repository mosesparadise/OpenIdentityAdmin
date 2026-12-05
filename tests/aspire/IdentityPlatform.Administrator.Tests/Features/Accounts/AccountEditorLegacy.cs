using System.Net;
using System.Security.Cryptography;
using System.Text;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Fixtures.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static IdentityPlatform.Administrator.Tests.Features.Accounts.AccountEditorWire;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Exercises a preexisting disabled credentialed user whose opaque native ID could otherwise collide with the proof route.</summary>
internal static class AccountEditorLegacy
{
    private const string LegacyId = "antiforgery";
    private const string LegacyName = "Legacy.Aster";
    private const string ExistingEmail = "prior@example.test";
    private const string ExistingPhone = "+15550100000";
    private const string ExistingClaim = "synthetic-profile-fixture";

    /// <summary>Seeds an existing native credential through the real Identity manager with unrelated flags and a preexisting claim.</summary>
    private static async Task<string> SeedAsync(ApplicationHttpFixture test)
    {
        await using var scope = test.Environment.Issuer.Account.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<PlatformUser>>();
        var user = new PlatformUser
        {
            Id = LegacyId,
            UserName = LegacyName,
            Email = ExistingEmail,
            EmailConfirmed = true,
            IsEnabled = false,
            PhoneNumber = ExistingPhone,
            PhoneNumberConfirmed = true
        };
        Assert.True((await users.CreateAsync(user, GovernanceAccounts.Password(test.Environment.Issuer.Account))).Succeeded);
        Assert.True((await users.AddClaimAsync(user, new System.Security.Claims.Claim(ExistingClaim, ExistingClaim))).Succeeded);
        return user.PasswordHash!;
    }

    /// <summary>Fetches and clears the optional address through opposite HTTP transports, preserving disabled state and unrelated native material.</summary>
    internal static async Task RequireAsync(ApplicationHttpFixture test, string proof)
    {
        var originalHash = await SeedAsync(test);
        using var read = await SendAsync(test, HttpMethod.Get, false, LegacyId);
        var profile = await ProfileAsync(test, read, HttpStatusCode.OK, LegacyName, ExistingEmail, enabled: false);
        Assert.Equal(LegacyId, profile.Id);
        using var clear = await SendAsync(test, HttpMethod.Put, false, LegacyId, LegacyName, version: profile.Tag, proof: proof);
        var changed = await ProfileAsync(test, clear, HttpStatusCode.OK, LegacyName, null, enabled: false);
        using var verify = await SendAsync(test, HttpMethod.Get, true, LegacyId);
        Assert.Equal(changed, await ProfileAsync(test, verify, HttpStatusCode.OK, LegacyName, null, enabled: false));
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var row = await db.Users.AsNoTracking().SingleAsync(user => user.Id == LegacyId, token);
        Assert.NotNull(row.PasswordHash);
        // Compare fingerprints so a failed assertion cannot write a credential hash into the test report.
        Assert.Equal(SHA256.HashData(Encoding.UTF8.GetBytes(originalHash)), SHA256.HashData(Encoding.UTF8.GetBytes(row.PasswordHash)));
        Assert.False(row.IsEnabled);
        Assert.False(row.EmailConfirmed);
        Assert.Null(row.Email);
        Assert.Null(row.NormalizedEmail);
        Assert.Equal(ExistingPhone, row.PhoneNumber);
        Assert.True(row.PhoneNumberConfirmed);
        Assert.True(await db.UserClaims.AnyAsync(claim => claim.UserId == LegacyId && claim.ClaimType == ExistingClaim && claim.ClaimValue == ExistingClaim, token));
        await AccountEditorEvidence.RequireAuditsAsync(test, LegacyId, AccountEditorEvidence.Updated);
    }
}
