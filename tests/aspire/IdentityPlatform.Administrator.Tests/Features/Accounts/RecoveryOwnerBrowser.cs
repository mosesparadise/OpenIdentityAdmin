using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Issuer.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Exercises owner-only issuer responses from a fresh browser, independently of pilot or administrator tickets.</summary>
internal static class RecoveryOwnerBrowser
{
    private const string Account = "/account/recovery/account", Confirm = "/account/recovery/confirm-address";
    private const string Csrf = "__RequestVerificationToken", AntiforgeryCookie = "__Host-pilot-antiforgery", Username = "username", Password = "password", Email = "email", Code = "code";
    private const string Verified = "You signed in to your recovery settings.", Confirmed = "Your recovery email is confirmed.";
    private static readonly string Independent = new('r', 200);
    private const string Credential = "synthetic-ordinary-owner-passphrase";

    /// <summary>Posts a real password to a fixed issuer route. The browser retains only antiforgery state after the result.</summary>
    internal static Task<bool> CheckAsync(ApplicationHttpFixture test, string username, string password, string email = "") =>
        PostAsync(test, Account, new()
        {
            [Username] = username,
            [Password] = password,
            [Email] = email
        }, Verified);

    /// <summary>Confirms the separately received mailbox code in a new browser.</summary>
    internal static Task<bool> ConfirmAsync(ApplicationHttpFixture test, string code) =>
        PostAsync(test, Confirm, new()
        {
            [Code] = code
        }, Confirmed);

    /// <summary>Verifies the issuer form, response route and absence of reusable authentication cookies.</summary>
    private static async Task<bool> PostAsync(ApplicationHttpFixture test, string path, Dictionary<string, string> fields, string success)
    {
        var token = TestContext.Current.CancellationToken;
        var cookies = new CookieContainer();
        using var browser = IssuerEnvironment.CreateBrowserClient(cookies);
        var uri = new Uri(test.Environment.Profile.Issuer, path);
        using var page = await browser.GetAsync(uri, token);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        fields[Csrf] = IssuerEnvironment.InputValue(await page.Content.ReadAsStringAsync(token), Csrf);
        using var form = new FormUrlEncodedContent(fields);
        using var result = await browser.PostAsync(uri, form, token);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.Equal(uri, result.RequestMessage?.RequestUri);
        Assert.All(cookies.GetAllCookies().Cast<Cookie>(), cookie => Assert.Equal(AntiforgeryCookie, cookie.Name));
        return (await result.Content.ReadAsStringAsync(token)).Contains(success, StringComparison.Ordinal);
    }

    /// <summary>Proves a password-bearing ordinary account outside the pilot can sign in only to recovery settings.</summary>
    internal static async Task RequireIndependentAsync(ApplicationHttpFixture test, CancellationToken token)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var user = new PlatformUser { UserName = Independent, NormalizedUserName = Independent.ToUpperInvariant(), LockoutEnabled = true };
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<PlatformUser>>();
        user.PasswordHash = hasher.HashPassword(user, Credential);
        await db.Users.AddAsync(user, token);
        await db.SaveChangesAsync(token);
        Assert.True(await CheckAsync(test, Independent, Credential));
        Assert.False(await db.Set<LocalIdentitySession>().AnyAsync(row => row.UserId == user.Id, token));
        Assert.False(await db.Set<OpenIddictEntityFrameworkCoreAuthorization>().AnyAsync(row => row.Subject == user.Id, token));
        Assert.False(await db.Set<OpenIddictEntityFrameworkCoreToken>().AnyAsync(row => row.Subject == user.Id, token));
        Assert.False(await db.Set<RecoveryRequest>().AnyAsync(row => row.UserId == user.Id, token));
        await RequireRestrictionsAsync(test, db, user, token);
    }

    /// <summary>Rejects second-factor and disabled targets and applies native lockout after consecutive wrong passwords.</summary>
    private static async Task RequireRestrictionsAsync(ApplicationHttpFixture test, PlatformDbContext db, PlatformUser user, CancellationToken token)
    {
        const string Wrong = "wrong-owner-password";
        const int Attempts = 5;
        await db.Entry(user).ReloadAsync(token);
        const string LegacySuffix = "!";
        user.UserName = Independent + LegacySuffix;
        user.NormalizedUserName = user.UserName.ToUpperInvariant();
        await db.SaveChangesAsync(token);
        Assert.False(await CheckAsync(test, user.UserName, Credential));
        user.UserName = Independent;
        user.NormalizedUserName = Independent.ToUpperInvariant();
        user.TwoFactorEnabled = true;
        await db.SaveChangesAsync(token);
        Assert.False(await CheckAsync(test, Independent, Credential));
        user.TwoFactorEnabled = false;
        user.IsEnabled = false;
        await db.SaveChangesAsync(token);
        Assert.False(await CheckAsync(test, Independent, Credential));
        user.IsEnabled = true;
        await db.SaveChangesAsync(token);
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            Assert.False(await CheckAsync(test, Independent, Wrong));
        }
        Assert.False(await CheckAsync(test, Independent, Credential));
        await db.Entry(user).ReloadAsync(token);
        Assert.True(user.LockoutEnd > test.Now);
        Assert.False(await db.Set<RecoveryRequest>().AnyAsync(row => row.UserId == user.Id, token));
    }
}
