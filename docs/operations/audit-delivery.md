# Deliver audit events to a private directory

Use this handoff to feed a trusted local collector from the same redacted records shown in [Audit history](audit-investigation.md). Delivery is disabled by default. Existing authentication and management transactions continue to commit their audit intents atomically even when no collector is available.

## Before enabling delivery

1. Apply the `AuditDelivery` migrations to both Platform and Sessions using the existing migrator. The migrations create an empty `AuditDispatch` table with a due-time index in each schema. No journal rows change. Downgrade stops if either affected table contains delivery history.
2. Budget disk space and inodes for one JSON file per event, including **all existing history**. Budget a database progress row for each event. This feature has no automatic purge. Alert on free space and on a growing backlog.
3. Provide a dedicated private Linux directory per store on persistent storage. Use an absolute path, mode `0700`, trusted ownership and trusted, non-symlink ancestors. Keep the directory separate from key rings, credentials, static assets and log roots. Only the service identity and its trusted collector should have access. All replicas for a store must see the same files. Require reliable exclusive creation, atomic no-replace publication and file and directory synchronization. Verify these on the actual volume before enabling multiple replicas.
4. Configure each owner separately. The Worker uses only Platform credentials. The Admin BFF uses only its Sessions credentials. Keep the issuer, Admin API and browser clients unconfigured.

| Service | Example environment settings | Records |
| --- | --- | --- |
| Worker | `AuditDelivery__Enabled=true`, `AuditDelivery__Directory=/var/lib/identity/platform-audit` | Platform |
| Admin BFF | `AuditDelivery__Enabled=true`, `AuditDelivery__Directory=/var/lib/identity/session-audit` | Browser and Ticket |

An invalid enable flag or unsafe configured directory prevents startup. A failure after startup leaves work recoverable. To pause delivery, disable it on every replica for the affected store and restart the service. Resume with the same directory. Changing directories does not copy acknowledged files.

## Collector contract

Read only final `*.json` files. Treat the contents as confidential. A version 1 document contains `version`, `id`, `journal` and `audit`. The filename stem equals the uppercase SHA-256 event key in `id`. Deduplicate by this key. Multiple events can share a correlation reference. The audit object follows the redacted search projection and can include public object IDs. It excludes ticket digests, session bindings, credential material and private payloads.

Files can arrive out of order. Use the event's UTC time for investigation. The service flushes a mode `0600` temporary file, publishes without replacement, verifies the bytes and syncs the directory before acknowledging. Keep final files unchanged and available for replay. A database acknowledgement records **local handoff only**. A downstream collector must independently confirm any further delivery and protect its copies. This feature configures no external network endpoint.

Use the [downstream forwarding rehearsal](audit-forwarding.md) to check independent receipts, duplicate delivery and recovery with disposable data.

See [audit retention planning](audit-retention.md) for a read-only estimate of old events and protected evidence.

## Monitor progress

See [queue diagnostics and the recovery drill](queue-diagnostics.md) for metric definitions, alert thresholds and handling of unavailable observations.

The default warning level reports failed handoffs. For counts of completed handoffs, set the logging level for `IdentityPlatform.Infrastructure.Features.AuditDelivery` to `Information` in each enabled host. The worker reports a journal and count or a fixed failure category. Keep sensitive database logging off. Alert on repeated errors or absent progress with pending work. At steady idle the worker waits 15 seconds between cycles. During catch-up the delay can fall to one second.

The ledger uses UTC Unix seconds. Journal 1 means Platform, 2 means Browser, and 3 means Ticket. The query below shows outstanding claims and retries in PostgreSQL. For Sessions replace `"platform"` with `"bff"`. For SQL Server use the same query with quoted identifiers enabled or replace double quotes with brackets.

```sql
SELECT "Journal", "Attempts", COUNT(*) AS outstanding, MIN("DueAt") AS earliest_due
FROM "platform"."AuditDispatch"
WHERE "DeliveredAt" IS NULL
GROUP BY "Journal", "Attempts";
```

Undiscovered events have no ledger row. For an occasional reconciliation, count entries missing a matching receipt. This query can scan history. Run it off peak. For session journals use schema `bff` on both tables and substitute `BrowserSessionAudit` with journal 2 or `AdminSessionAudit` with journal 3.

```sql
SELECT COUNT(*) AS undiscovered
FROM "platform"."SecurityAuditIntent" AS e
WHERE NOT EXISTS (
    SELECT 1 FROM "platform"."AuditDispatch" AS d
    WHERE d."Journal" = 1 AND d."EventId" = e."Id"
);
```

## Recover interrupted work

For acknowledged handoffs, use the [read-only integrity check](audit-integrity.md) to locate affected pages before any operator-led recovery.

- A processing lease lasts 60 seconds. Keep replica clocks synchronized. Shutdown or a lost acknowledgement can leave an active lease. Wait for expiry and the next poll. A new owner verifies an identical file before completing the row. The previous owner cannot acknowledge the new revision.
- A failed attempt schedules another probe after 5, 10, 20, 40 or 80 seconds. After the sixth consecutive unsuccessful claim the counter saturates and the worker probes hourly. Other events continue. The 20-second cancellation budget is cooperative. Synchronous filesystem operations can outlast it. Investigate blocked storage calls before restarting a stalled process.
- For an outage, check the mount, capacity, permissions, database readiness and migration status. Restore the same storage and observe the backlog draining. Never replay an account change or clear a delivery table to force a retry.
- For conflicting bytes, a symlink or an untrusted file, pause all publishers and the collector. Preserve evidence in restricted storage, investigate the source and destination, then quarantine the conflicting file under the incident procedure. Resume only when the directory is trusted. A changed redaction policy can also cause a mismatch. Never replace evidence automatically.
- After a crash, ignore files containing `.partial-`. Remove abandoned temporary files only after stopping all publishers and checking for active writes. Restore the directory and database consistently from backup. Reconcile the collector by event key. If a completed file is lost, recover it from backup. Completed rows are not automatically republished.
