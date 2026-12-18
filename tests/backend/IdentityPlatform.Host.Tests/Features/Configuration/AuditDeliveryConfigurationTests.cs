using IdentityPlatform.Core.Features.Audit;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.QueueDiagnostics;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using BrowserSetup = IdentityPlatform.Admin.Bff.Features.Storage.Setup;
using WorkerSetup = IdentityPlatform.Worker.Features.Storage.Setup;

namespace IdentityPlatform.Host.Tests.Features.Configuration;

/// <summary>Check the real owning host registrations and the private handoff boundary.</summary>
public sealed class AuditDeliveryConfigurationTests
{
    private const string Enabled = "AuditDelivery:Enabled", Destination = "AuditDelivery:Directory", Provider = "Database:Provider";
    private const string Postgres = "PostgreSql", Platform = "ConnectionStrings:platform", Sessions = "ConnectionStrings:adminsessions";
    private const string Connection = "Host=localhost;Database=unused", Invalid = "private-canary", Relative = "relative";
    private const string Extension = ".json", Outside = "outside";

    /// <summary>Enabled registration must never grant a host the other store or start an unrequested dispatcher.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_DeliveryConfiguration_When_BothOwnersAreComposed_Then_OnlyTheirOwnJournalsAreRegistered(bool enabled)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var worker = WebApplication.CreateBuilder();
            Configure(worker.Configuration, Platform, directory.FullName, enabled);
            WorkerSetup.AddStorage(worker);
            await using var platform = worker.Build();
            var browser = WebApplication.CreateBuilder();
            Configure(browser.Configuration, Sessions, directory.FullName, enabled);
            BrowserSetup.AddStorage(browser);
            await using var sessions = browser.Build();
            var jobs = platform.Services.GetServices<IHostedService>();
            Assert.Equal(enabled, jobs.OfType<AuditDeliveryWorker<PlatformDbContext>>().Any());
            Assert.Empty(jobs.OfType<AuditDeliveryWorker<AdminSessionDbContext>>());
            Assert.Single(jobs.OfType<QueueSampler<PlatformDbContext>>());
            Assert.Empty(jobs.OfType<QueueSampler<AdminSessionDbContext>>());
            var local = sessions.Services.GetServices<IHostedService>();
            Assert.Equal(enabled, local.OfType<AuditDeliveryWorker<AdminSessionDbContext>>().Any());
            Assert.Empty(local.OfType<AuditDeliveryWorker<PlatformDbContext>>());
            Assert.Equal(enabled, local.OfType<QueueSampler<AdminSessionDbContext>>().Any());
            Assert.Empty(local.OfType<QueueSampler<PlatformDbContext>>());
            Assert.Empty(directory.GetFiles());
        }
        finally { directory.Delete(true); }
    }

    /// <summary>Reject invalid options without exposing provided material. Unconfigured service collections remain inert.</summary>
    [Fact]
    public void Given_UnsafeSpoolConfiguration_When_Enabled_Then_StartupRejectsWithoutEchoingThePath()
    {
        var config = new ConfigurationManager();
        var services = new ServiceCollection();
        services.AddAuditDelivery<PlatformDbContext>(config);
        Assert.Empty(services);
        config[Enabled] = Invalid;
        Assert.Throws<InvalidOperationException>(() => services.AddAuditDelivery<PlatformDbContext>(config));
        config[Enabled] = bool.TrueString;
        config[Destination] = Relative;
        var error = Assert.Throws<InvalidOperationException>(() => services.AddAuditDelivery<PlatformDbContext>(config));
        Assert.DoesNotContain(Relative, error.Message);
        Assert.Empty(services);
    }

    /// <summary>Never follow a destination symlink, publish after cancellation or leave temporary files after racing writes.</summary>
    [Fact]
    public async Task Given_AValidEvent_When_ReplayedOrCancelled_Then_OnlyOnePrivateFileCanBePublished()
    {
        const string action = "UserCreated", accepted = "Accepted", user = "User";
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var spool = new AuditSpool(directory.FullName);
            var dispatch = new AuditDispatch { EventId = Guid.NewGuid(), Journal = AuditJournal.Platform };
            var entry = new AuditEntry(DateTimeOffset.UnixEpoch, action, accepted, user, null, user, null, Invalid, null);
            var path = Path.Combine(directory.FullName, AuditSpool.Key(dispatch) + Extension);
            var target = Path.Combine(directory.FullName, Outside);
            var token = TestContext.Current.CancellationToken;
            await File.WriteAllTextAsync(target, Invalid, token);
            File.CreateSymbolicLink(path, target);
            await Assert.ThrowsAnyAsync<InvalidOperationException>(() => spool.PublishAsync(dispatch, entry, token));
            Assert.Equal(Invalid, await File.ReadAllTextAsync(target, token));
            File.Delete(path);
            File.Delete(target);
            using var stop = new CancellationTokenSource();
            await stop.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => spool.PublishAsync(dispatch, entry, stop.Token));
            Assert.Empty(directory.GetFiles());
            await Task.WhenAll(spool.PublishAsync(dispatch, entry, token), spool.PublishAsync(dispatch, entry, token));
            Assert.Equal(path, Assert.Single(directory.GetFiles()).FullName);
            if (OperatingSystem.IsLinux())
            {
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
            }
        }
        finally { directory.Delete(true); }
    }

    /// <summary>Configure only a synthetic database belonging to this host.</summary>
    private static void Configure(ConfigurationManager configuration, string key, string path, bool enabled)
    {
        configuration[Provider] = Postgres;
        configuration[key] = Connection;
        configuration[Enabled] = enabled.ToString();
        configuration[Destination] = path;
    }
}
