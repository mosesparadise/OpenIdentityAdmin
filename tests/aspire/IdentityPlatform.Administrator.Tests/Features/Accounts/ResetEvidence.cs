using System.Net;
using System.Security.Cryptography;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Tests.Fixtures;
using IdentityPlatform.Worker.Features.Recovery;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Uses the public forms and real mail consumer without including submitted data in failure output.</summary>
internal static class ResetEvidence
{
    internal const string Start = "/account/forgot-password", Finish = "/account/reset-password", AdminPath = "/account/recovery/reset";
    internal const string Name = "ordinary.self.service", Old = OrdinarySessionAdmissionTests.Password, New = "Updated-synthetic-credential-2!";
    internal const string Username = "Username", Email = "Email", Code = "Code", Password = "Password";
    private const string Check = "Check your email", Changed = "Password changed", Failed = "We couldn’t reset your password.";
    private const string Cookie = "Set-Cookie";
    internal static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Creates an isolated key for one set of issuers and workers.</summary>
    internal static string Key()
    {
        const int Size = 32;
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(Size));
    }

    /// <summary>Compares public guidance, status, redirect and cookie behavior for every syntactically valid request.</summary>
    internal static async Task RequestAsync(OrdinarySessionBrowser browser, string name = Name, string address = RecoveryMailbox.Address)
    {
        var form = await browser.FormAsync(Start);
        form[Username] = name;
        form[Email] = address;
        using var response = await browser.PostAsync(Start, form);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.False(response.Headers.Contains(Cookie));
        Assert.True(await OrdinarySessionBrowser.ContainsAsync(response, Check));
        Assert.False(await OrdinarySessionBrowser.ContainsAsync(response, address));
        Assert.False(await OrdinarySessionBrowser.ContainsAsync(response, name));
    }

    /// <summary>Accepts only the intended fixed page and envelope in a controlled SMTP inbox.</summary>
    internal static async Task<string> ReceiveAsync(BrowserHttpsFixture host, string path = Finish, string recipient = RecoveryMailbox.Address)
    {
        const int Seconds = 25;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(Token);
        deadline.CancelAfter(TimeSpan.FromSeconds(Seconds));
        using var mailbox = new RecoveryMailbox();
        using var worker = Consumer(host, mailbox, enabled: path == Finish);
        var inbox = mailbox.ReceiveAsync(deadline.Token, new Uri(host.Profile.Issuer, path), recipient);
        Assert.True(await worker.DispatchAsync(deadline.Token));
        Assert.False(await worker.DispatchAsync(deadline.Token));
        return await inbox;
    }

    /// <summary>Constructs a real worker against the same provider and clock with independent opt-in.</summary>
    internal static RecoveryMailWorker Consumer(BrowserHttpsFixture host, RecoveryMailbox mailbox, bool enabled)
    {
        var services = host.IssuerServices;
        return new RecoveryMailWorker(services.GetRequiredService<IServiceScopeFactory>(), mailbox.Start(host.Profile.Issuer),
            host.Issuer.Account.Journey.Clock, NullLogger<RecoveryMailWorker>.Instance,
            enabled ? services.GetRequiredService<SelfServiceResetPolicy>() : null);
    }

    /// <summary>Uses the native proof in a separate form, without echoing the posted credential on errors.</summary>
    internal static async Task<bool> CompleteAsync(OrdinarySessionBrowser browser, string code, string password = New)
    {
        var form = await browser.FormAsync(Finish);
        form[Code] = code;
        form[Password] = password;
        using var response = await browser.PostAsync(Finish, form);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(await OrdinarySessionBrowser.ContainsAsync(response, code));
        var changed = await OrdinarySessionBrowser.ContainsAsync(response, Changed);
        Assert.Equal(!changed, await OrdinarySessionBrowser.ContainsAsync(response, Failed));
        return changed;
    }

    /// <summary>Rechecks the issuer's original credential, username, destination, profile status and administrative role.</summary>
    internal static async Task RequireBindingAsync(PlatformDbContext db, OrdinarySessionBrowser browser, string id, string code)
    {
        const string Different = "different-identity", Address = "different@example.test";
        var user = await db.Users.SingleAsync(item => item.Id == id, Token);
        var stamp = user.SecurityStamp;
        user.UserName = Different;
        user.NormalizedUserName = Different.ToUpperInvariant();
        await db.SaveChangesAsync(Token);
        Assert.False(await CompleteAsync(browser, code));
        user.UserName = Name;
        user.NormalizedUserName = Name.ToUpperInvariant();
        user.Email = Address;
        user.NormalizedEmail = Address.ToUpperInvariant();
        await db.SaveChangesAsync(Token);
        Assert.False(await CompleteAsync(browser, code));
        user.Email = RecoveryMailbox.Address;
        user.NormalizedEmail = RecoveryMailbox.Address.ToUpperInvariant();
        user.SecurityStamp = Guid.NewGuid().ToString();
        await db.SaveChangesAsync(Token);
        Assert.False(await CompleteAsync(browser, code));
        user.SecurityStamp = stamp;
        user.IsEnabled = false;
        await db.SaveChangesAsync(Token);
        Assert.False(await CompleteAsync(browser, code));
        user.IsEnabled = true;
        var role = await db.Roles.Where(row => row.Name == GrantCases.Identity).Select(row => row.Id).SingleAsync(Token);
        var membership = new IdentityUserRole<string> { RoleId = role, UserId = id };
        db.Add(membership);
        await db.SaveChangesAsync(Token);
        Assert.False(await CompleteAsync(browser, code));
        db.Remove(membership);
        await db.SaveChangesAsync(Token);
        db.ChangeTracker.Clear();
    }

    /// <summary>Prevents a second message even after consumption and reassignment to a new confirmed recipient.</summary>
    internal static async Task RequireCooldownAsync(BrowserHttpsFixture host, PlatformDbContext db, OrdinarySessionBrowser browser, string id)
    {
        const string OtherName = "another-reset-owner", OtherAddress = "replacement@example.test";
        await db.Users.Where(row => row.Id == id).ExecuteUpdateAsync(update => update.SetProperty(row => row.Email, OtherAddress)
            .SetProperty(row => row.NormalizedEmail, OtherAddress.ToUpperInvariant()), Token);
        await RequestAsync(browser, Name, OtherAddress);
        await OrdinarySessionCandidates.SeedAsync(host, OtherName);
        await RequestAsync(browser, OtherName);
        var row = await db.Set<RecoveryRequest>().AsNoTracking().SingleAsync(Token);
        Assert.True(row.UserId == id && row.Consumed && row.Verifier is null);
    }

    /// <summary>Checks anonymous request equivalence for unconfirmed and disabled accounts.</summary>
    internal static async Task RequireIneligibleAsync(PlatformDbContext db, OrdinarySessionBrowser browser, string id)
    {
        var users = db.Users.Where(row => row.Id == id);
        await users.ExecuteUpdateAsync(update => update.SetProperty(row => row.EmailConfirmed, false), Token);
        await RequestAsync(browser);
        await users.ExecuteUpdateAsync(update => update.SetProperty(row => row.EmailConfirmed, true).SetProperty(row => row.IsEnabled, false), Token);
        await RequestAsync(browser);
        await users.ExecuteUpdateAsync(update => update.SetProperty(row => row.IsEnabled, true), Token);
        Assert.False(await db.Set<RecoveryRequest>().AnyAsync(Token));
    }

    /// <summary>After cooldown expiry the permanent closure marker alone prevents a fresh request.</summary>
    internal static async Task RequireClosedAsync(PlatformDbContext db, OrdinarySessionBrowser browser, string id)
    {
        db.Add(new ClosedAccountSubject { SubjectId = id });
        await db.SaveChangesAsync(Token);
        await RequestAsync(browser);
        Assert.False(await db.Set<RecoveryRequest>().AnyAsync(row => !row.Consumed, Token));
    }

    /// <summary>Completes the higher-priority reset through the independent administrator-assisted form.</summary>
    internal static async Task RequireAdministratorAsync(OrdinarySessionBrowser browser, string replacement)
    {
        const string AdminCode = "code", AdminPassword = "password", Success = "Your password was changed.";
        var form = await browser.FormAsync(AdminPath);
        form[AdminCode] = replacement;
        form[AdminPassword] = New;
        using var result = await browser.PostAsync(AdminPath, form);
        Assert.True(await OrdinarySessionBrowser.ContainsAsync(result, Success));
    }
}
