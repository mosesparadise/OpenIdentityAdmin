using System.Diagnostics;
using System.Globalization;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.AuditForwarding;
using IdentityPlatform.Infrastructure.Features.AuditIntegrity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Measure whole-journal evidence and authenticated receiver passes on the same stable set of acknowledged files.</summary>
internal sealed class AuditWorkloadFiles : IDisposable
{
    private const int PageSize = 128, Sweeps = 3;
    private const string Separator = "|";
    private readonly CollectorCredentials credentials;
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory();
    private readonly DirectoryInfo remote;
    internal string Local
    {
        get;
    }

    /// <summary>Clean up partial directory initialization if creating either store or the test credentials fails.</summary>
    internal AuditWorkloadFiles()
    {
        if (!OperatingSystem.IsLinux())
        {
            root.Delete(true);
            throw new PlatformNotSupportedException();
        }
        try
        {
            Local = Directory.CreateDirectory(Path.Combine(root.FullName, nameof(Local)), Private).FullName;
            remote = Directory.CreateDirectory(Path.Combine(root.FullName, nameof(remote)), Private);
            credentials = new CollectorCredentials();
        }
        catch
        {
            root.Delete(true);
            throw;
        }
    }

    private const UnixFileMode Private = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    /// <summary>Repeat the digest on the frozen copy. Restart the receiver before confirming every file by HEAD alone.</summary>
    internal async Task<object> MeasureAsync(DbContext db, AuditJournal journal, int count, CancellationToken token)
    {
        var snapshot = Guid.NewGuid();
        var sweepMs = new double[Sweeps];
        string? expected = null;
        for (var index = 0; index < Sweeps; index++)
        {
            var timer = Stopwatch.StartNew();
            var result = await HandoffVerification.CaptureAsync(db, journal, Local, snapshot, token);
            sweepMs[index] = timer.Elapsed.TotalMilliseconds;
            Assert.NotNull(result.Record);
            Assert.Contains(Separator + journal + Separator + count.ToString(CultureInfo.InvariantCulture) + Separator,
                result.Record, StringComparison.Ordinal);
            expected ??= result.Record;
            Assert.Equal(expected, result.Record);
        }
        var before = remote.GetFiles().Length;
        var publishMs = await PassAsync(db, journal, count, true, token);
        Assert.Equal(before + count, remote.GetFiles().Length);
        var reconcileMs = await PassAsync(db, journal, count, false, token);
        Assert.Equal(before + count, remote.GetFiles().Length);
        return new
        {
            journal = journal.ToString(),
            count,
            sweepMs,
            publishMs,
            reconcileMs
        };
    }

    /// <summary>Require the exact number of verified items, pages, requests and writes, including the final partial page.</summary>
    private async Task<double[]> PassAsync(DbContext db, AuditJournal journal, int count, bool publish, CancellationToken token)
    {
        await using var receiver = new DisposableCollector(remote.FullName, journal);
        await receiver.StartAsync(credentials, token);
        using var client = credentials.Connect(receiver.Port);
        var forwarder = new AuditForwarder(client);
        var samples = new List<double>();
        for (var offset = 0; offset < count; offset += PageSize)
        {
            var timer = Stopwatch.StartNew();
            var result = await forwarder.RunAsync(db, journal, Local, offset / PageSize, publish, token);
            samples.Add(timer.Elapsed.TotalMilliseconds);
            var expected = Math.Min(count - offset, PageSize);
            Assert.Equal(new ForwardReport(ForwardState.Confirmed, expected, expected, offset + expected < count), result);
        }
        Assert.Equal(publish ? count : 0, receiver.Writes);
        Assert.Equal(count + receiver.Writes, receiver.Requests);
        return samples.ToArray();
    }

    /// <summary>Destroy the synthetic keys and both private temporary copies, including on failed assertions.</summary>
    public void Dispose()
    {
        credentials.Dispose();
        root.Delete(true);
    }
}
