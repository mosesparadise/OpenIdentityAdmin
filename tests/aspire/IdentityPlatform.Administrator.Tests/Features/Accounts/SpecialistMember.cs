using System.Net;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Sessions;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Administrator.Tests.Fixtures.Governance;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Owns a separate enrolled administrator and real browser session to observe the effect of another operator's role changes.</summary>
internal sealed class SpecialistMember(HttpClient browser, string userId) : IDisposable
{
    internal HttpClient Browser => browser;
    internal string Id => userId;

    /// <summary>Authenticates an eligible member using their own native password and factor, independently of the operator session.</summary>
    internal static async Task<SpecialistMember> CreateAsync(ApplicationHttpFixture test, string role = GrantCases.Auditor, CookieContainer? sharedCookies = null)
    {
        var actor = test.Environment.Issuer.Account;
        var id = await GovernanceAccounts.AddAsync(actor, platformMember: false);
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var username = await db.Users.Where(user => user.Id == id).Select(user => user.UserName).SingleAsync(token);
        await MembershipAsync(db, id, role, present: true);
        var cookies = sharedCookies ?? new CookieContainer();
        var browser = ApplicationHttpFixture.Client(test.Environment.Profile.ClientUri, cookies);
        try
        {
            using var issuer = ApplicationHttpFixture.Client(test.Environment.Profile.Issuer, cookies);
            await ApplicationHttpFixture.SignInBrowserAsync(test.Environment, browser, issuer, username!, GovernanceAccounts.Password(actor),
                async () => FactorOracle.UnusedCode(FactorScenario.Seed, (await IssuerContinuationProviderFixture.AcceptedCodesAsync(actor.Journey)).ToHashSet(StringComparer.Ordinal)));
            return new(browser, id);
        }
        catch { browser.Dispose(); throw; }
    }

    /// <summary>Reads this operator's original signed access deadline from their own BFF session, independently of the test fixture's first actor.</summary>
    internal async Task<DateTimeOffset> AccessExpiryAsync(ApplicationHttpFixture test)
    {
        await using var scope = test.Environment.Client.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AdminSessionDbContext>();
        var row = await db.Set<AdminSessionTicket>().AsNoTracking().SingleAsync(ticket => ticket.Subject == userId && ticket.RevokedAt == null,
            TestContext.Current.CancellationToken);
        var ticket = scope.ServiceProvider.GetRequiredService<SessionTicketCodec>().Unprotect(row)!;
        var access = BrowserAccessCredential.Read(ticket.Properties, test.Now)!;
        return new JsonWebToken(access.Value).ValidTo;
    }

    /// <summary>Changes only the independent observer's secondary bundle to exercise union of currently effective role grants.</summary>
    internal async Task OverlapAsync(ApplicationHttpFixture test, bool present)
    {
        await using var scope = test.Scope();
        await MembershipAsync(scope.ServiceProvider.GetRequiredService<PlatformDbContext>(), userId, GrantCases.Identity, present);
    }

    /// <summary>Uses one retained session to call the real protected Users directory, checking the permission on each request.</summary>
    internal async Task RequireDirectoryAsync(HttpStatusCode status)
    {
        using var result = await browser.GetAsync(UserDirectoryData.BrowserCollection, TestContext.Current.CancellationToken);
        Assert.Equal(status, result.StatusCode);
    }

    /// <summary>Installs or removes an explicit fixture membership without altering the governed role grant under test.</summary>
    private static async Task MembershipAsync(PlatformDbContext db, string id, string role, bool present)
    {
        var token = TestContext.Current.CancellationToken;
        var roleId = await db.Roles.Where(row => row.Name == role).Select(row => row.Id).SingleAsync(token);
        if (present)
        {
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = id, RoleId = roleId });
            await db.SaveChangesAsync(token);
        }
        else
        {
            Assert.Equal(1, await db.UserRoles.Where(row => row.UserId == id && row.RoleId == roleId).ExecuteDeleteAsync(token));
        }
    }

    /// <summary>Releases the member's cookie-backed client without disposing the operator's fixture.</summary>
    public void Dispose() => browser.Dispose();
}
