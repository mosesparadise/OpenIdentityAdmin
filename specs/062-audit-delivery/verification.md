# Audit delivery verification

[Register](tasks.md) · [Operator recovery guide](../../docs/operations/audit-delivery.md) · [Approved requirements](../../docs/approved-v0.2/00-prd.md)

## Controls and regression scenarios

| Item | Control | Evidence |
| --- | --- | --- |
| AD01 | FR-12, NFR-02. Preserve existing journal and migration history. | BrowserAuditMigrationTests and MigrationCompatibilityTests exercise populated upgrades with exact migration IDs and physical due-index witnesses. ConsentPolicyUpgradeTests exercises empty Platform rollback. AuditDeliveryTests checks empty Sessions rollback and both populated downgrade guards. |
| AD02 | FR-12, NFR-08. Deliver only reviewed fields. | AuditProjection is shared with search. AuditDeliveryTests seeds distinct journals with identical row IDs, private bindings and a digest. It checks the files for leaked values, approved labels, correlating references and independent event keys. AuditDeliveryConfigurationTests covers mode, cancellation, symlink and competing publication. |
| AD03 | FR-12, NFR-07. Bound discovery and elect one owner. | Given_CompetingDispatchers races distinct relational connections for new and expired claims. It checks batch continuation, aborted transactions, a lower ID inserted behind the cursor and eventual rediscovery after wrapping. |
| AD04 | FR-12, NFR-06. Survive a lost acknowledgement without replaying the business operation. | Given_CompetingDispatchers reconstructs a document from the second context after expiry and rejects stale completions. Given_SeparateJournals checks six consecutive failures, exact retry windows, a conflicting file, successful independent work and recovery without another journal insert. |
| AD05 | FR-12, NFR-08. Maintain service and database ownership. | AuditDeliveryConfigurationTests composes Worker and Admin BFF storage separately. Given_SeparateJournals starts and stops the hosted session dispatcher against both databases. The runbook describes progress logging, reconciliation, storage assumptions and recovery limits. |

## Independent review

- Architecture and security review confirmed the store boundaries and called out the risk of losing a directory entry after a power loss. Publication now flushes the file and synchronizes its Linux parent directory before acknowledgement, including on replay.
- Operations and performance review identified full-history scans and retry starvation. Each sweep visits at most 2,048 source keys per pass, takes at most 16 missing records and advances a volatile cursor. Indexed due work is processed separately, up to 16 per journal. Losing the cursor restarts discovery from the beginning.
- Test review led to reconstruction on replay, explicit downgrade error and surviving receipt checks, a real cursor wrap and schema constraints against unreachable work. Each ledger permits only its own journals, a bounded attempt count and exactly one of a due time or completion time.

## Local results

- The final filtered Persistence run passed 14 cases without skips on PostgreSQL and SQL Server. Filters covered AuditDeliveryTests, BrowserAuditMigrationTests, BrowserCoordinationUpgradeWitnessTests, ConsentPolicyUpgradeTests and MigrationCompatibilityTests with the frozen producer. Native discovery matched all 94 enrolled persistence cases.
- Both real-provider ProtectedDocumentHttpTests passed through Aspire and HTTPS. All eight selected host checks and all five architecture checks passed.
- The 65 non-browser contract cases passed. Generated types and the five-contract comparison against `dddc8ab` passed. The apphost and issuer selection suites passed 17 checks. The mutation harness passed 67 controls.
- The first concurrent solution build reached the 300-second script limit. The unchanged `python3 scripts/check-static-analysis.py --self-test` command then passed with the warmed build, including style, quality and seeded rejection checks.

The first PR workflow detected an outdated independent standard-partition count. The two added cases per provider bring the standard partition to 365, PostgreSQL to 1,914 and SQL Server to 2,021. The original selection assertion failed locally before correction. The 16 selection and evidence suites passed 188 checks afterward. The inventory still requires exact names, provider traits and disjoint partitions.

## Limits

A verified file is a local handoff. No downstream acknowledgement, tamper proof, automatic retention, production deployment, power-loss simulation, recovery-time objective or representative throughput measurement is claimed. The two services keep their existing credentials. No new HTTP or browser operation was added.
