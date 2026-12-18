# Queue diagnostics and recovery drill

Use these signals to decide which service to investigate and whether its last observation is reliable. No new endpoint, exporter destination or paging service is installed. The existing OpenTelemetry pipeline exports metrics when the operator configures `OTEL_EXPORTER_OTLP_ENDPOINT`. Use a protected collector and restrict dashboard and log access. Route the event codes below through the host log sink. Keep provider exception logging and sensitive database logging disabled.

## Identify the owner

| Meter | Values of the `queue` label | What counts as pending |
| --- | --- | --- |
| `IdentityPlatform.Worker.Queues` | `ApplicationGrants`, `SubjectGrants` | Queued or processing |
| Same Worker | `CatalogueDeletion`, `AccountDeletion` | Queued catalogue changes or pending account deletions |
| Same Worker, delivery enabled | `Platform` | Outstanding Platform leases and scheduled retries |
| `IdentityPlatform.Sessions.Queues`, delivery enabled | `Browser`, `Ticket` | Outstanding leases and retries in the corresponding BFF journal |

Each replica observes the shared database. Keep instance identity on the resource. Compare fresh observations across replicas and avoid summing shared backlogs. Monitor stopped grants and deletions requiring intervention through the authorized job status. Mail and periodic maintenance are outside these four job queues.

## Read the measurements

Instrument names below are SDK names. Exporters may normalize units and names. Each measurement has a fixed `queue` label. Only the outcomes counter adds `outcome`.

| Instrument | Interpretation |
| --- | --- |
| `identity.queue.available` | 1 after a successful sample, 0 before the first success or on failure. This reports sampler health only. |
| `identity.queue.sample.age` | Seconds since the last good sample. Until first success the age, delay, pending and capped gauges are absent. Failed reads preserve the prior values. |
| `identity.queue.pending` | Estimate capped at 64. Includes future leases and retries for audit. |
| `identity.queue.capped` | 1 when the sample found more than 64 rows. Exactly 64 reports 0. |
| `identity.queue.delay` | Seconds since the oldest runnable job was observed or updated, or seconds past the earliest audit due time. Empty queues and future times report zero. |
| `identity.queue.polls` | Successful job page reads or audit discovery reads, including empty pages. Check changes per instance independently from sampler health. |
| `identity.audit.discovered` | Missing ledger candidates returned for processing, at most 16 per discovery page. Races and rediscovery can repeat candidates. |
| `identity.audit.outcomes` | Count by outcome. Only `Confirmed` means the current lease acknowledged local publication. `Contended` means another claimant won. `Retry` and `SlowRetry` mean a failed handoff was rescheduled. `Unconfirmed` covers uncertain attempts and expired ownership. `ReadFailure` covers a failed processing pass. |

The sampler waits 30 seconds after each cycle. Each queue has its own scope and a cooperative five-second budget. Queries select up to 65 timestamps per indexed state. A grant moving between two reads can appear twice or be missed until the next cycle. Check trends before acting. Delay measures time since observation, so a large active batch can be old. A journal entry without a ledger row is invisible to pending and delay. Use [journal reconciliation](audit-delivery.md#monitor-progress) when discovery stalls.

## Configure alerts and respond

1. Monitor instance availability independently. Investigate a missing stream, no increase in polls for five minutes on an expected live owner, or a sample age above two minutes. Check the collector, service, credentials, database readiness, migration level and blocked storage calls. A stopped service cannot emit its own alert. Account for restarts and the collector interval.
2. Event **2203** reports three consecutive failed samples on one queue. **2204** means reads resumed. Confirm availability and sample freshness before trusting counts.
3. Event **2201** reports a delay of at least 300 seconds. **2202** means delay fell below that threshold. These transitions are independent of probe failures and emitted once per change per process. Alert on the gauges too in case the log sink was down. Check the oldest affected job through approved operations before intervening. Never resubmit a security mutation to test progress.
4. Investigate every `SlowRetry` and sustained increases in `Retry`, `Unconfirmed` or `ReadFailure`. Use the [private handoff recovery procedure](audit-delivery.md#recover-interrupted-work). A rescheduled failure can have zero delay for an hour. A delay recovery event or another successful handoff does not resolve a conflicting file. Confirm that the affected receipt completed and reconcile the collector separately.

## Rehearse with disposable infrastructure

Run from the repository root on Linux with the pinned .NET SDK and Docker. The tests start disposable PostgreSQL and SQL Server containers in sequence, seed synthetic data and clean up private temporary files. Keep test output restricted.

```sh
dotnet test --project tests/persistence/IdentityPlatform.Persistence.Tests --parallel none \
  --filter-class '*OperationalDiagnosticsTests' --filter-class '*AuditDeliveryTests'
dotnet test --project tests/backend/IdentityPlatform.Host.Tests \
  --filter-class '*QueueDiagnosticsTests' --filter-class '*AuditDeliveryConfigurationTests'
```

- In the mixed-queue scenario expect the cap flag to change at 65, future work to stay pending at zero delay, and the overdue Ticket observation to stay independent of Browser.
- The conflicting-file scenario places synthetic bytes at a final path. Five retries precede one hourly probe. A different event completes. The failed record stays pending even during backoff. The fixture removes only its own synthetic conflict and advances its test clock. Verify two Platform confirmations, one per session journal and zero remaining Platform receipts awaiting delivery. Preserve and quarantine actual incident evidence under the operator procedure.
- The host scenarios force sample failures, a logger failure and a throwing metrics subscriber. Verify alert suppression, separate recovery events and owner-specific exports. These tests exercise local failure handling. Validate production alert routing, volume durability and restore objectives separately.
