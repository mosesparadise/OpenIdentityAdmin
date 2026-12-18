# Audit handoff integrity verification

[Spec](spec.md) · [Tasks](tasks.md) · [Operator drill](../../docs/operations/audit-integrity.md)

## Requirements and scenarios

| Task | Witness |
| --- | --- |
| HI01 · FR-12, NFR-08 | `AuditIntegrityTests.Given_PublishedFormat` fixes an independent event ID, SHA-256 key and complete UTF-8 version-one document. The provider test uses actual publisher files with the verifier's batch projection. |
| HI02 · FR-12, NFR-02 | `Given_AcknowledgedFiles` uses the same ID in all three journals, an overdue but unacknowledged receipt, a missing source and more than a page of acknowledged receipts. Two ordered pages must account for every Ticket receipt with one matching file. |
| HI03 · NFR-08 | `Given_SuspectEntries` checks missing files, symlinks, hard links, a FIFO and a directory. `Given_PrivateFiles` covers permissions, zero length and an oversized file. `Given_LinuxArchitectures` checks native flag selection. |
| HI04 · FR-12, NFR-08 | `Given_OneJournal` composes only the selected store and freezes the journal and operation. `Given_UnsafeOptions` covers invalid input and provisioning. `Given_VerificationOutcomes` checks exit codes for clean completion, findings, more pages, empty pages and the scan ceiling. |
| HI05 · NFR-02/06 | `Given_AcknowledgedFiles` runs the production command with only the selected connection usable. A stale Sessions schema remains stale. The command reports a changed byte, a changed source projection, an absent file, an unsafe link and orphaned evidence. Before and after snapshots and filesystem assertions check preservation. Restoring an archived Browser file clears the finding independently of Ticket verification. |

## Review dispositions

- Architecture review identified a potentially excessive index offset. Page numbers now stop at 8191 with a separate result for additional work beyond the ceiling. Empty pages cannot report successful verification.
- Security review identified different Linux open flags on x86 and ARM. The publisher and verifier now select directory and no-follow flags for the calling ABI. File checks use an opened directory, relative no-follow reads, single-link and mode checks plus metadata comparison before and after reading.
- Test review added the independent encoding fixture and tightened the hard-link case. Its target uses private permissions to isolate link-count rejection.

## Limits

Evidence covers Linux x64. ARM flag selection is checked in code without executing native ARM calls. The tests do not model malicious control of the host, simultaneous compromise of the journal and spool, power failure, independent archival custody, downstream ingestion or the reference workload. Deep page offsets can require additional index reads. A complete sweep requires a stable view. The command cannot repair evidence or prove the intent behind a mismatch.

## Local evidence, 18 December 2026

Linux x64, .NET SDK 10.0.405, Docker 28.4.0 and the fixture's pinned PostgreSQL 18 and SQL Server 2022 images. All data and credentials were synthetic and disposable.

- The [provider drill](../../docs/operations/audit-integrity.md#rehearse-with-disposable-evidence) ran with `--no-build` after build. Both new cases passed. A second run including `AuditDeliveryTests` and `AuditRetentionTests` passed eight cases with no skips on the rebuilt infrastructure assembly.
- The focused Host run included the integrity, delivery configuration, retention configuration, Migrator configuration, Migrator store selection and administrator registration input tests. All 74 passed with no skips. `dotnet test --project tests/architecture/IdentityPlatform.Architecture.Tests --no-build` passed all five.
- Complete native persistence inventory verification matched `eng/persistence-test-matrix.json`. The matrix requires 50 persistence scenarios per provider and 2,564 Host cases. The 17 selection, evidence, coverage and mutation-tool suites passed 255 checks. `python3 scripts/check_code_quality.py` passed after naming the test constants.
- `python3 scripts/check-static-analysis.py --self-test` passed the full solution build with zero warnings and errors, formatting, style, quality checks and rejection of all three seeded defects.

## CI execution deadline

[Run 50400663838](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50400663838/job/155502355699) reached the 660-second process deadline in the SQL Server BrowserSessions Product group. The artifact contained an unfinished results stream. That run cannot establish acceptance. The same step took 484–619 seconds across the six preceding successful pull requests.

The [test runner](../../docs/engineering/project-layout.md#administrator-browser-sessions) now separates login and callback tests into SignIn. Both providers retain the original 98 identities across Product (54) and SignIn (44). Each invocation retains the 660-second deadline and each job retains its 20-minute limit. This adds one invocation per provider and increases the required coverage reports from 122 to 124. No coverage floor changes.

Local native discovery matched all 3,303 administrator identities. For each provider the new filters selected exactly the previous Product identity set without overlap, and all four groups accounted for 322 browser session cases. The browser matrix, browser session selection, administrator selection, coverage identity, bounds, gate and CI scope suites passed 120 checks.
