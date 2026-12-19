using System.Diagnostics;
using System.Text.Json;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Keep process-wide queue counters, CPU and allocations isolated from competing test collections.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class AuditWorkloadIsolation
{
    public const string Name = "audit-workload";
}

/// <summary>Exercise native audit components in a disposable topology. Emit measurements only after all invariants hold.</summary>
[Collection(AuditWorkloadIsolation.Name)]
public sealed class AuditWorkloadTests(ITestOutputHelper output)
{
    private const string Profile = "IDENTITY_AUDIT_WORKLOAD", Large = "million", Marker = "AUDIT_WORKLOAD ";
    private const int SmallPlatform = 257, SmallSession = 33, LargePlatform = 1025, LargeSession = 129;
    private const int SmallHistory = 4096, Million = 1_000_000, ShortSamples = 12, LongSamples = 100;
    private const AuditJournal Platform = AuditJournal.Platform, Browser = AuditJournal.Browser, Ticket = AuditJournal.Ticket;

    /// <summary>Use a bounded CI profile by default. The explicit larger investigation profile retains the same correctness checks.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_SyntheticHistory_When_WorkersCompete_Then_AllJournalsRecoverAndReconcile(string provider)
    {
        var (platform, session, total, samples) = SelectProfile();
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider);
        await using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var sessions = scope.ServiceProvider.GetRequiredService<AdminSessionDbContext>();
        using var files = new AuditWorkloadFiles();
        using var process = Process.GetCurrentProcess();
        var cpu = process.TotalProcessorTime;
        var allocated = GC.GetTotalAllocatedBytes();
        var elapsed = Stopwatch.StartNew();
        await AuditWorkloadData.SeedAsync(db, sessions, platform, session, fixture.Token);
        var delivery = await new AuditWorkloadDelivery(fixture, files.Local).DrainAsync(db, sessions, platform, session);
        var handoffs = new[]
        {
            await files.MeasureAsync(db, Platform, platform, fixture.Token),
            await files.MeasureAsync(sessions, Browser, session, fixture.Token),
            await files.MeasureAsync(sessions, Ticket, session, fixture.Token)
        };
        var historyMs = await AuditWorkloadData.ExtendAsync(db, platform, total, fixture.Token);
        var reads = await AuditWorkloadReads.MeasureAsync(fixture, samples);
        output.WriteLine(Marker + JsonSerializer.Serialize(new
        {
            provider,
            platform,
            session,
            total,
            samples,
            delivery,
            handoffs,
            historyMs,
            reads,
            elapsedMs = elapsed.Elapsed.TotalMilliseconds,
            cpuMs = (process.TotalProcessorTime - cpu).TotalMilliseconds,
            allocatedBytes = GC.GetTotalAllocatedBytes() - allocated
        }));
    }

    /// <summary>Require an explicit opt-in for the million-row journal and reject misspelled profile names.</summary>
    private static (int Platform, int Sessions, int History, int Samples) SelectProfile() =>
        Environment.GetEnvironmentVariable(Profile) switch
        {
            null or "" => (SmallPlatform, SmallSession, SmallHistory, ShortSamples),
            Large => (LargePlatform, LargeSession, Million, LongSamples),
            _ => throw new InvalidOperationException()
        };
}
