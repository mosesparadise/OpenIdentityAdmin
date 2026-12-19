using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using IdentityPlatform.Core.Features.Audit;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.AuditIntegrity;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Migrator.Composition;
using IdentityPlatform.Migrator.Features.AuditIntegrity;
using IdentityPlatform.Migrator.Features.Operations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Verify = IdentityPlatform.Migrator.Features.AuditIntegrity.Setup;

namespace IdentityPlatform.Host.Tests.Features.Configuration;

/// <summary>Exercise journal isolation and unsafe file handling without using a real credential or changing publisher state.</summary>
public sealed class AuditIntegrityTests
{
    private const string Command = "verify-audit-handoff", Operation = "Operation", Journal = "AuditIntegrity:Journal";
    private const string DirectorySetting = "AuditIntegrity:Directory", Page = "AuditIntegrity:Page", Provision = "LocalDevelopment:ProvisionRuntimeRoles";
    private const string Provider = "Database:Provider", Postgres = "PostgreSql", Connection = "Host=localhost;Database=unused";
    private const string Platform = "ConnectionStrings:platform", Sessions = "ConnectionStrings:adminsessions";
    private const string PlatformName = "Platform", Browser = "Browser", Ticket = "Ticket", Private = "private-canary", Missing = "/unused";
    private const string ActionName = "UserCreated", Accepted = "Accepted", User = "User";
    private const string Event = "11111111-1111-1111-1111-111111111111";
    private const string ExpectedDispatchDigest = "8266EDC6281BB125D92EE4B539CCA1325726BD1E57F44F45080FC4EC15DAC6D5";
    private const string Document = """
        {"version":1,"id":"8266EDC6281BB125D92EE4B539CCA1325726BD1E57F44F45080FC4EC15DAC6D5","journal":"Platform","audit":{"occurredAt":"1970-01-01T00:00:00+00:00","action":"UserCreated","outcome":"Accepted","actorType":"User","actorId":null,"targetType":"User","targetId":null,"correlation":"private-canary","relatedCorrelation":null}}
        """;
    private static readonly AuditDispatch Dispatch = new() { Journal = AuditJournal.Platform, EventId = Guid.Parse(Event) };

    /// <summary>Do not mistake ARM directory and symlink controls for the x86 Linux flags.</summary>
    [Fact]
    public void Given_LinuxArchitectures_When_OpeningFiles_Then_OnlyKnownFlagsAreSelected()
    {
        const int ArmDirectory = 0x4000, ArmNoFollow = 0x8000, X64Directory = 0x10000, X64NoFollow = 0x20000;
        Assert.Equal((ArmDirectory, ArmNoFollow), AuditDirectory.Flags(Architecture.Arm64));
        Assert.Equal((X64Directory, X64NoFollow), AuditDirectory.Flags(Architecture.X64));
        Assert.Throws<PlatformNotSupportedException>(() => AuditDirectory.Flags(Architecture.Wasm));
    }

    /// <summary>Freeze version one independently of the writer and verifier to detect a common encoding regression.</summary>
    [Fact]
    public void Given_PublishedFormat_When_Encoding_Then_TheVersionOneFixtureMatchesExactly()
    {
        var entry = new AuditEntry(DateTimeOffset.UnixEpoch, ActionName, Accepted, User, null, User, null, Private, null);
        Assert.Equal(ExpectedDispatchDigest, AuditSpool.Key(Dispatch));
        Assert.Equal(Document, Encoding.UTF8.GetString(AuditSpool.Encode(Dispatch, entry)));
    }

    /// <summary>Bind the command and journal before any reload, without registering the other database or a publisher.</summary>
    [Theory]
    [InlineData(PlatformName, false)]
    [InlineData(Browser, true)]
    [InlineData(Ticket, true)]
    public void Given_OneJournal_When_Composed_Then_OnlyItsOwnStoreIsRegistered(string journal, bool sessions)
    {
        var builder = Create(journal);
        builder.Configuration[sessions ? Platform : Sessions] = Private;
        builder.AddConfigurations().ConfigureServices();
        using var host = builder.Build();
        builder.Configuration[Operation] = null;
        builder.Configuration[Journal] = sessions ? PlatformName : Ticket;
        Assert.Equal(MigratorOperation.Integrity, host.Services.GetRequiredService<SelectedCommand>().Operation);
        var request = host.Services.GetRequiredService<IntegrityRequest>();
        Assert.Equal(journal, request.Journal.ToString());
        Assert.Equal(0, request.Page);
        Assert.Equal(sessions, builder.Services.Any(service => service.ServiceType == typeof(AdminSessionDbContext)));
        Assert.Equal(!sessions, builder.Services.Any(service => service.ServiceType == typeof(PlatformDbContext)));
        Assert.Null(host.Services.GetService<AuditSpool>());
    }

    /// <summary>Reject numeric partitions, relative paths, unbounded offsets, role provisioning and invalid page syntax.</summary>
    [Theory]
    [InlineData(Journal, null)]
    [InlineData(Journal, "2")]
    [InlineData(Journal, "browser")]
    [InlineData(DirectorySetting, Private)]
    [InlineData(DirectorySetting, null)]
    [InlineData(Page, "-1")]
    [InlineData(Page, "8192")]
    [InlineData(Page, "+1")]
    [InlineData(Provision, "true")]
    public void Given_UnsafeOptions_When_Configuring_Then_StartupFailsClosed(string setting, string? value)
    {
        var builder = Create(PlatformName);
        builder.Configuration[setting] = value;
        var error = Assert.ThrowsAny<ArgumentException>(() => builder.AddConfigurations().ConfigureServices());
        Assert.DoesNotContain(Private, error.Message);
    }

    /// <summary>Clean completion, incomplete traversal, empty pages and findings are distinct even when findings span pages.</summary>
    [Fact]
    public void Given_VerificationOutcomes_When_Reporting_Then_OnlyCleanFinalWorkSucceeds()
    {
        var clean = new HandoffReport(PlatformName, 0, false, 1, 1, 0, 0, 0, 0);
        Assert.Equal(0, Verify.ExitCode(clean));
        const int LastPage = 8191;
        Assert.Equal(6, Verify.ExitCode(clean with
        {
            HasMore = true,
            Page = LastPage
        }));
        Assert.Equal(4, Verify.ExitCode(clean with
        {
            HasMore = true
        }));
        Assert.Equal(5, Verify.ExitCode(clean with
        {
            Verified = 0,
            Examined = 0
        }));
        Assert.Equal(3, Verify.ExitCode(clean with
        {
            HasMore = true,
            Verified = 0,
            MissingSource = 1
        }));
    }

    /// <summary>Do not follow a final symlink or hard link, open a FIFO, or replace any unsafe evidence.</summary>
    [Fact]
    public async Task Given_SuspectEntries_When_Verified_Then_BytesAndLinksStayUntouched()
    {
        const string Link = "ln", Pipe = "mkfifo";
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var bytes = Encoding.UTF8.GetBytes(Document);
            var path = Path.Combine(directory.FullName, AuditSpool.FileName(Dispatch));
            var other = Path.Combine(directory.FullName, Private);
            using var files = new PrivateHandoff(directory.FullName);
            Assert.Equal(FileFinding.Missing, files.Compare(Dispatch, bytes));
            await File.WriteAllBytesAsync(other, bytes, TestContext.Current.CancellationToken);
            if (!OperatingSystem.IsLinux())
            {
                throw new PlatformNotSupportedException();
            }
            File.SetUnixFileMode(other, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            File.CreateSymbolicLink(path, other);
            Assert.Equal(FileFinding.Unsafe, files.Compare(Dispatch, bytes));
            Assert.Equal(other, new FileInfo(path).LinkTarget);
            File.Delete(path);
            await CreateEntryAsync(Link, other, path);
            Assert.Equal(FileFinding.Unsafe, files.Compare(Dispatch, bytes));
            File.Delete(path);
            await CreateEntryAsync(Pipe, path);
            Assert.Equal(FileFinding.Unsafe, files.Compare(Dispatch, bytes));
            File.Delete(path);
            Directory.CreateDirectory(path);
            Assert.Equal(FileFinding.Unsafe, files.Compare(Dispatch, bytes));
            Assert.Equal(bytes, await File.ReadAllBytesAsync(other, TestContext.Current.CancellationToken));
        }
        finally { directory.Delete(true); }
    }

    /// <summary>Check size and modes independently from the byte comparison.</summary>
    [Fact]
    public void Given_PrivateFiles_When_ModeOrLengthChanges_Then_OnlyExactPrivateContentPasses()
    {
        if (!OperatingSystem.IsLinux())
        {
            throw new PlatformNotSupportedException();
        }
        const long Oversized = 1048577;
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var bytes = Encoding.UTF8.GetBytes(Document);
            var path = Path.Combine(directory.FullName, AuditSpool.FileName(Dispatch));
            using var files = new PrivateHandoff(directory.FullName);
            File.WriteAllBytes(path, bytes);
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.GroupRead);
            Assert.Equal(FileFinding.Unsafe, files.Compare(Dispatch, bytes));
            File.SetUnixFileMode(path, UnixFileMode.UserRead);
            Assert.Equal(FileFinding.Verified, files.Compare(Dispatch, bytes));
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            File.WriteAllBytes(path, []);
            Assert.Equal(FileFinding.Changed, files.Compare(Dispatch, bytes));
            using (var stream = File.OpenWrite(path))
            {
                stream.SetLength(Oversized);
            }
            Assert.Equal(FileFinding.Unsafe, files.Compare(Dispatch, bytes));
            Assert.Equal(Oversized, new FileInfo(path).Length);
        }
        finally { directory.Delete(true); }
    }

    /// <summary>Use Linux utilities directly with isolated test paths, without shell evaluation.</summary>
    private static async Task CreateEntryAsync(string utility, params string[] paths)
    {
        var start = new ProcessStartInfo(utility) { UseShellExecute = false };
        foreach (var path in paths)
        {
            start.ArgumentList.Add(path);
        }
        using var process = Process.Start(start)!;
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, process.ExitCode);
    }

    /// <summary>Supply unused local credentials with all defaults disabled.</summary>
    private static HostApplicationBuilder Create(string journal)
    {
        var builder = new HostApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.Configuration[Operation] = Command;
        builder.Configuration[Provider] = Postgres;
        builder.Configuration[Journal] = journal;
        builder.Configuration[DirectorySetting] = Missing;
        builder.Configuration[Platform] = Connection;
        builder.Configuration[Sessions] = Connection;
        return builder;
    }
}
