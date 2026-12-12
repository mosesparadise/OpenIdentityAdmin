using System.Net;
using System.Net.Mail;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Registration;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Tests.Fixtures;
using IdentityPlatform.Worker.Features.Recovery;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;
using static IdentityPlatform.Administrator.Tests.Features.Accounts.RegistrationHttpTests;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Verifies independent recipient ownership, global queue bounds and the last permitted mail attempt.</summary>
[Collection("administrator-bootstrap")]
public sealed class RegistrationBoundaryTests(BootstrapFixture fixture)
{
    private const string Another = "another@example.test", Alternative = "another.owner", Name = "Username";
    private const string Created = "Account created", Correction = "Choose an available username";
    private const int Capacity = 4096, Attempts = 4, LeaseSeconds = 45;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Two proven recipients racing for one normalized name keep separate proofs and receive no implicit access.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_IndependentRecipients_When_TheSameNameIsChosen_Then_TheOtherProofStillWorks(string provider)
    {
        var clock = new FactorClock(DateTimeOffset.UtcNow);
        await using var issuer = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true, registrationKey: NewKey(), clock: clock);
        var origin = issuer.Profile.Issuer;
        using var first = new OrdinarySessionBrowser(origin, origin);
        using var second = new OrdinarySessionBrowser(origin, origin);
        await RequestAsync(first, RecoveryMailbox.Address);
        var left = await CompletionAsync(first, await ReceiveAsync(issuer, clock));
        await RequestAsync(second, Another);
        var right = await CompletionAsync(second, await ReceiveAsync(issuer, clock, address: Another));
        right[Name] = Owner.ToUpperInvariant();
        var results = await Task.WhenAll(CreateAsync(first, left), CreateAsync(second, right));
        Assert.Single(results, created => created);
        var retry = results[0] ? right : left;
        retry[Name] = Alternative;
        Assert.True(await CreateAsync(results[0] ? second : first, retry));
        await using var scope = issuer.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var users = await db.Users.Where(row => row.Email == Another || row.Email == RecoveryMailbox.Address).ToArrayAsync(Token);
        Assert.Equal(2, users.Length);
        Assert.Equal(results[0] ? Another : RecoveryMailbox.Address, users.Single(row => row.UserName == Alternative).Email);
        foreach (var user in users)
        {
            Assert.False(await db.Set<LocalIdentitySession>().AnyAsync(row => row.UserId == user.Id, Token));
            Assert.False(await db.Set<OpenIddictEntityFrameworkCoreAuthorization>().AnyAsync(row => row.Subject == user.Id, Token));
            Assert.False(await db.Set<OpenIddictEntityFrameworkCoreToken>().AnyAsync(row => row.Subject == user.Id, Token));
        }
    }

    /// <summary>Requires clear post-proof guidance when a name was taken by the other recipient.</summary>
    private static async Task<bool> CreateAsync(OrdinarySessionBrowser browser, Dictionary<string, string> fields)
    {
        using var response = await browser.PostAsync(Finish, fields);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var created = await OrdinarySessionBrowser.ContainsAsync(response, Created);
        Assert.Equal(!created, await OrdinarySessionBrowser.ContainsAsync(response, Correction));
        return created;
    }

    /// <summary>Reserves the final queue slot and checks that failed deliveries stop even after every lease expires.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_OneQueueSlot_When_TheRelayFails_Then_AdmissionAndRetriesStayBounded(string provider)
    {
        var clock = new FactorClock(DateTimeOffset.UtcNow);
        await using var issuer = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true, registrationKey: NewKey(), clock: clock);
        using var browser = new OrdinarySessionBrowser(issuer.Profile.Issuer, issuer.Profile.Issuer);
        var services = issuer.IssuerServices;
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var queue = db.Set<RegistrationRequest>();
        const string IdFormat = "N";
        queue.AddRange(Enumerable.Range(1, Capacity - 1).Select(_ => new RegistrationRequest
        {
            Id = Guid.NewGuid(),
            Recipient = Guid.NewGuid().ToString(IdFormat),
            Delivered = true,
            Envelope = [1],
            ExpiresAt = long.MaxValue
        }));
        await db.SaveChangesAsync(Token);
        await RequestAsync(browser, RecoveryMailbox.Address);
        Assert.Equal(Capacity, await queue.CountAsync(Token));
        await RequestAsync(browser, Another);
        Assert.Equal(Capacity, await queue.CountAsync(Token));
        using var mailbox = new RecoveryMailbox();
        var stopped = mailbox.Start(issuer.Profile.Issuer);
        mailbox.Stop();
        using var worker = new RegistrationMailWorker(services.GetRequiredService<IServiceScopeFactory>(), stopped,
            services.GetRequiredService<RegistrationProtection>(), clock, NullLogger<RegistrationMailWorker>.Instance);
        for (var i = 0; i < Attempts; i++)
        {
            await Assert.ThrowsAnyAsync<SmtpException>(() => worker.DispatchAsync(Token));
            Assert.False(await worker.DispatchAsync(Token));
            clock.Now += TimeSpan.FromSeconds(LeaseSeconds);
        }
        Assert.False(await worker.DispatchAsync(Token));
        Assert.Equal(Attempts, (await queue.SingleAsync(row => !row.Delivered, Token)).Attempts);
    }
}
