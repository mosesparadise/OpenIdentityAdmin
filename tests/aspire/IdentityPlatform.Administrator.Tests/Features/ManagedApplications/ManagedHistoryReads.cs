using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Counts issuer reader calls across cache admission without retaining SQL, parameters or token data.</summary>
internal sealed class ManagedHistoryReads : DbCommandInterceptor
{
    private long reads;

    /// <summary>Starts a new interval after setup or returns the number of row advances including end-of-reader probes.</summary>
    internal long Reset() => Interlocked.Exchange(ref reads, 0);

    /// <summary>Observe completed relational queries without altering command disposal or results.</summary>
    public override InterceptionResult DataReaderDisposing(DbCommand command, DataReaderDisposingEventData eventData, InterceptionResult result)
    {
        Interlocked.Add(ref reads, eventData.ReadCount);
        return result;
    }
}
