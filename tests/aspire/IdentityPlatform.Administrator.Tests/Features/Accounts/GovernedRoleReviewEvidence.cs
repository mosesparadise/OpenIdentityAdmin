using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using static IdentityPlatform.Administrator.Tests.Features.Accounts.GovernedRoleWire;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Separately observes both version inputs and distinguishes the legitimate empty native grant set from a damaged specialist grant.</summary>
internal static class GovernedRoleReviewEvidence
{
    private const string FixtureClaim = "synthetic.review.observation", Granted = "granted", Allowed = "allowed";

    /// <summary>Reconciles every temporary native observation before the normal issuer mutation and audit assertions run.</summary>
    internal static async Task RequireAsync(ApplicationHttpFixture test)
    {
        var role = await GrantState.RoleIdAsync(test.Environment.Issuer.Account, GrantCases.Auditor);
        var original = await ReadAsync(test, role, true, true);
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await RequireTagsAsync(test, db, role, original);
        await RequireGrantsAsync(test, db, role);
        Assert.Equal(original, await ReadAsync(test, role, false, true));
    }

    /// <summary>Changes one version dimension at a time while the target grant remains present and the initiating administrator stays eligible.</summary>
    private static async Task RequireTagsAsync(ApplicationHttpFixture test, PlatformDbContext db, string role, string original)
    {
        var token = TestContext.Current.CancellationToken;
        var target = db.Roles.Where(row => row.Id == role);
        var stamp = await target.Select(row => row.ConcurrencyStamp).SingleAsync(token);
        var stampOnly = Guid.NewGuid().ToString();
        Assert.Equal(1, await target.ExecuteUpdateAsync(set => set.SetProperty(row => row.ConcurrencyStamp, stampOnly), token));
        string stampVersion;
        try
        {
            stampVersion = await RequireStaleAsync(test, role, original);
        }
        finally { Assert.Equal(1, await target.ExecuteUpdateAsync(set => set.SetProperty(row => row.ConcurrencyStamp, stamp), token)); }
        var authority = db.Set<AdministratorGovernance>();
        var revision = await authority.Select(row => row.AuthorityRevision).SingleAsync(token);
        Assert.Equal(1, await authority.ExecuteUpdateAsync(set => set.SetProperty(row => row.AuthorityRevision, revision + 1), token));
        try
        {
            Assert.NotEqual(stampVersion, await RequireStaleAsync(test, role, original));
        }
        finally { Assert.Equal(1, await authority.ExecuteUpdateAsync(set => set.SetProperty(row => row.AuthorityRevision, revision), token)); }
    }

    /// <summary>Reads the new representation and verifies the original tag admits no pending change.</summary>
    private static async Task<string> RequireStaleAsync(ApplicationHttpFixture test, string role, string original)
    {
        var current = await ReadAsync(test, role, true, true);
        Assert.NotEqual(original, current);
        await AccountEditorWire.DeniedAsync(SendAsync(test, role, true, false, original), HttpStatusCode.PreconditionFailed);
        return current;
    }

    /// <summary>Retains every native claim identity while temporarily removing its permission meaning and introducing one out-of-bundle value.</summary>
    private static async Task RequireGrantsAsync(ApplicationHttpFixture test, PlatformDbContext db, string role)
    {
        var token = TestContext.Current.CancellationToken;
        var claims = db.RoleClaims.Where(row => row.RoleId == role);
        Assert.False(await claims.AnyAsync(row => row.ClaimType == FixtureClaim, token));
        var count = await claims.Where(row => row.ClaimType == GrantCases.ClaimType).ExecuteUpdateAsync(set => set.SetProperty(row => row.ClaimType, FixtureClaim), token);
        try
        {
            Assert.True(count > 0);
            foreach (var direct in new[] { true, false })
            {
                using var response = await SendAsync(test, role, direct);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
                Assert.Empty(json.RootElement.GetProperty(Granted).EnumerateArray());
                Assert.Contains(Grant, json.RootElement.GetProperty(Allowed).EnumerateArray().Select(value => value.GetString()));
            }
            await RequireMalformedAsync(test, db, role, token);
        }
        finally
        {
            Assert.Equal(count, await claims.Where(row => row.ClaimType == FixtureClaim).ExecuteUpdateAsync(set => set.SetProperty(row => row.ClaimType, GrantCases.ClaimType), token));
        }
    }

    /// <summary>Supplies one invalid specialist grant without altering any original claim row or its generated key.</summary>
    private static async Task RequireMalformedAsync(ApplicationHttpFixture test, PlatformDbContext db, string role, CancellationToken token)
    {
        var invalid = new IdentityRoleClaim<string> { RoleId = role, ClaimType = GrantCases.ClaimType, ClaimValue = Assign };
        db.RoleClaims.Add(invalid);
        await db.SaveChangesAsync(token);
        try
        {
            foreach (var direct in new[] { true, false })
            {
                await AccountEditorWire.DeniedAsync(SendAsync(test, role, direct), HttpStatusCode.ServiceUnavailable);
            }
        }
        finally
        {
            Assert.Equal(1, await db.RoleClaims.Where(row => row.RoleId == role && row.Id == invalid.Id).ExecuteDeleteAsync(token));
        }
    }
}
