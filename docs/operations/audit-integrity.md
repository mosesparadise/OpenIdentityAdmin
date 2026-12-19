# Verify acknowledged audit handoffs

Run this check when reconciling a restore, investigating a collector discrepancy or checking for missing or changed private files. It compares the final bytes of acknowledged handoffs to the version-one document reconstructed from the current journal. It never republishes, repairs, deletes or acknowledges a file. A match does not prove independent custody. Coordinated changes to both stores, unacknowledged events, extra files and downstream copies are outside this check.

For a frozen backup, [capture and compare separately signed evidence](audit-evidence.md) to detect coordinated changes after independent capture.

## Prepare a consistent view

1. Use the Migrator build matching the store's migration history. Select a single journal from the table. Supply its read-only database identity via the secret store. Allow reading its migration history, dispatch ledger and journal. Leave `LocalDevelopment__ProvisionRuntimeRoles` unset or set it to `false`. Set `Database__Provider` to `PostgreSql` or `SqlServer`.
2. Use a trusted Linux host with libc `statx` support. Mount the correct [private directory](audit-delivery.md) read-only if possible. The directory must already exist at an absolute path, mode 0700, with trusted ownership and no symlink ancestors. Keep paths and credentials out of command arguments and logs. Supply the directory via `AuditIntegrity__Directory`.
3. For a complete sweep, use a consistent database and volume copy or pause all publishers for the store and prevent concurrent moves. A live check describes one page at a time. New acknowledgements can change the ordering between pages. Prefer an off-peak window and monitor database I/O.
4. Always provide the explicit operation. The existing Migrator default is a database upgrade. Run from the published installation, starting at page zero.

| `AuditIntegrity:Journal` | Database secret | Directory |
| --- | --- | --- |
| `Platform` | `ConnectionStrings__platform` | Worker handoff directory |
| `Browser` | `ConnectionStrings__adminsessions` | Admin BFF handoff directory |
| `Ticket` | `ConnectionStrings__adminsessions` | Admin BFF handoff directory |

```sh
dotnet IdentityPlatform.Migrator.dll --Operation verify-audit-handoff --AuditIntegrity:Journal Platform --AuditIntegrity:Page 0
```

For a source checkout use `dotnet run --project src/migrations/IdentityPlatform.Migrator --` followed by the same options. No service or collector needs to be started. Check Browser and Ticket separately even if both use the same directory.

## Interpret each page

Each completed comparison prints one JSON document. It identifies the journal and page and gives `examined`, `verified`, `missing`, `changed`, `unsafe`, `missingSource` and `hasMore`. No file names, event identifiers, source values or connection details are included. Only rows with a completed acknowledgement and no due time qualify. Use [queue diagnostics](queue-diagnostics.md) separately for missing receipts or pending work.

| Exit | Meaning and response |
| --- | --- |
| 0 | All files on this nonempty page match and there is no next page. Check the results of earlier pages before closing the sweep. |
| 1 | Verification could not finish. Check schema history, permissions, mount, OS support and availability. No valid report was produced. |
| 2 | Configuration was rejected. Check the operation, journal, connection, directory and page number. |
| 3 | At least one finding. Preserve evidence and investigate. Record `hasMore` even if the current page failed. |
| 4 | This page matches and more work remains. Increment the page by one. |
| 5 | No acknowledged rows on this page. Confirm journal selection, delivery status and page numbering. No file was verified. |
| 6 | The last supported page matches but additional acknowledgements remain. Record incomplete coverage. |

The verifier reads up to 129 ordered ledger keys and compares up to 128 files in each pass. Page numbers range from 0 through 8191. The index offset grows on later pages. The ceiling covers 1,048,576 acknowledgements per journal. If page 8191 has more rows, record the incomplete sweep regardless of exit code. No result covers later records. Each command has a cooperative 60-second deadline. A blocked filesystem call can outlast it.

## Investigate findings

Restrict all incident material. On a consistent copy, reproduce the affected page by selecting the corresponding journal from `AuditDispatch` with `DueAt IS NULL` and `DeliveredAt IS NOT NULL`, ordered by the database's native ascending `EventId`. Skip 128 times the page number and inspect at most 128 results. Journal numbers are Platform 1, Browser 2 and Ticket 3. The publisher derives each filename stem from the uppercase SHA-256 hex digest of UTF-8 `audit-handoff-v1/<journal name>/<lowercase hyphenated event GUID>`. Keep that mapping in the restricted investigation environment.

- **Missing source** means a receipt lacks its expected journal event. Investigate schema, restore consistency and unauthorized changes. The verifier cannot reconstruct the file and does not inspect it.
- **Missing** means the expected final file was absent. Confirm the mount and restore the original from a trusted archive using the incident procedure. A completed receipt prevents ordinary redelivery.
- **Changed** means the private regular file differs from the expected bytes. Preserve both observations. Check publisher version and redaction policy before attributing intent.
- **Unsafe** covers links, nonregular entries, unacceptable permissions, files above 1 MiB, unreadable evidence or observed replacement. Final files must be singly linked and mode 0400 or 0600. Do not follow a suspect link or change its permissions to make the check pass.

Pause publishers and the collector before operator-led recovery. Preserve originals and validate the recovery source. Never clear a receipt or repeat the business operation. Recheck the affected page, then repeat the sweep on a stable view. Confirm downstream custody separately.

## Rehearse with disposable evidence

Run on Linux with the pinned SDK, Docker, `ln` and `mkfifo`. The provider drill verifies changed and missing records, an orphan receipt, a stale schema and restoration of an archived synthetic file. It exercises the real command and checks that database snapshots and suspect files remain intact.

```sh
dotnet test --project tests/persistence/IdentityPlatform.Persistence.Tests --parallel none --filter-class '*AuditIntegrityTests'
dotnet test --project tests/backend/IdentityPlatform.Host.Tests --filter-class '*AuditIntegrityTests'
```
