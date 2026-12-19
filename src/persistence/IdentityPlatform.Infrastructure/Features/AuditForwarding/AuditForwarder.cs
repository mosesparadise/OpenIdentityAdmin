using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.AuditIntegrity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.AuditForwarding;

/// <summary>Only a nonempty confirmed page has no outstanding work within its boundary.</summary>
internal enum ForwardState
{
    Confirmed, Empty, LocalFinding, Oversized, Missing, Conflict, Rejected, Deferred, Unavailable
}

/// <summary>Stop at the first unconfirmed item. No identifier, path or response material crosses this boundary.</summary>
internal sealed record ForwardReport(ForwardState State, int Examined, int Confirmed, bool HasMore);

/// <summary>One explicit page on a stable copy. A fresh invocation always reconciles before attempting delivery.</summary>
internal sealed class AuditForwarder(ReceiptClient receiver)
{
    private const int DeadlineSeconds = 60, RetryDelayMilliseconds = 250;

    /// <summary>Check every source before opening a connection. A damaged page never releases a partial batch.</summary>
    internal async Task<ForwardReport> RunAsync(DbContext db, AuditJournal journal, string directory, int page,
        bool publish, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(DeadlineSeconds));
        var batch = new List<ForwardDocument>(HandoffVerification.PageSize);
        var report = await HandoffVerification.InspectPageAsync(db, journal, directory, page, (receipt, bytes) =>
        {
            if (ForwardDocument.Stage(receipt, bytes) is { } item)
            {
                batch.Add(item);
            }
        }, deadline.Token);
        if (report.Examined == 0)
        {
            return new(ForwardState.Empty, 0, 0, false);
        }
        if (batch.Count != report.Examined)
        {
            var finding = report.Verified != report.Examined ? ForwardState.LocalFinding : ForwardState.Oversized;
            return new(finding, report.Examined, 0, report.HasMore);
        }
        var confirmed = 0;
        foreach (var document in batch)
        {
            var state = await TransferAsync(document, publish, deadline.Token);
            deadline.Token.ThrowIfCancellationRequested();
            if (state != ReceiptState.Confirmed)
            {
                return new(Failure(state), report.Examined, confirmed, report.HasMore);
            }
            confirmed++;
        }
        return new(ForwardState.Confirmed, report.Examined, confirmed, report.HasMore);
    }

    /// <summary>Only a missing receipt authorizes PUT. Resolve one uncertain write with HEAD before at most one replay.</summary>
    private async Task<ReceiptState> TransferAsync(ForwardDocument document, bool publish, CancellationToken token)
    {
        var current = await receiver.SendAsync(document, false, token);
        if (!publish || current != ReceiptState.Missing)
        {
            return current;
        }
        var result = await receiver.SendAsync(document, true, token);
        if (result != ReceiptState.Unavailable)
        {
            return result;
        }
        await Task.Delay(RetryDelayMilliseconds, token);
        current = await receiver.SendAsync(document, false, token);
        return current == ReceiptState.Missing ? await receiver.SendAsync(document, true, token) : current;
    }

    /// <summary>Keep transport failure distinct from absent or conflicting custody.</summary>
    private static ForwardState Failure(ReceiptState state) => state switch
    {
        ReceiptState.Conflict => ForwardState.Conflict,
        ReceiptState.Missing => ForwardState.Missing,
        ReceiptState.Deferred => ForwardState.Deferred,
        ReceiptState.Unavailable => ForwardState.Unavailable,
        ReceiptState.Rejected => ForwardState.Rejected,
        _ => throw new InvalidOperationException()
    };
}
