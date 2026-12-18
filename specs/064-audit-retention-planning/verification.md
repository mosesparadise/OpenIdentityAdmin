# Audit retention planning verification

[Spec](spec.md) · [Tasks](tasks.md) · [Operator drill](../../docs/operations/audit-retention.md)

## Requirements and scenarios

| Task | Evidence |
| --- | --- |
| RP01 · NFR-10 | `AuditRetentionConfigurationTests.Given_ValidPeriod` and `Given_InvalidPeriod` cover the proposed default, minimum and maximum, invalid signs, whitespace, overflow and invalid values. `AuditRetentionTests.Given_RetainedEvidence` freezes the clock and checks strict cutoff equality in seconds and ticks. |
| RP02 · FR-12, NFR-02 | `Given_RetainedEvidence` uses the same ID across all three journals with different receipt states. It exercises missing receipts, future and overdue retries, successful handoff and a tied full window with more rows. |
| RP03 · FR-12, NFR-10 | `Given_AuditModels` compares both provider models with the 11 reviewed foreign keys. The persistence drill includes a cascading clone detail and a restricted grant approval and audit, deployment evidence and a retained deletion job. |
| RP04 · FR-12, NFR-08 | The same drill protects linked Platform and Browser events, a newer inbound link from outside the sample, registration, subject-grant progress, logout evidence and a retained administrator ticket. It exercises an unrecognized event and checks the command output for private canaries, identifiers, digest and connection text. |
| RP05 · NFR-02/08/10 | `Given_SelectionChanges` covers mutable configuration after composition. `Given_ProvisioningOrMissingSessions` rejects incompatible startup. The persistence drill runs the real Migrator on both engines, compares database snapshots and checks cancellation. A stale Sessions history must yield an empty stdout, fixed stderr, failure exit and unchanged migration history. |

## Independent reviews and limits

Architecture review identified a possible fallback to upgrade on configuration reload. The command is captured during configuration. The planner uses the registered contexts' providers for schema checks. Security and compliance review expanded protection beyond foreign keys to include registration, recovery, account deletion, deployment and subject-grant evidence. The test review added the stale second-store case and the foreign-key inventory guard.

The report contains no raw event data. It reads the two stores sequentially, so the observations can change during a run. Correlation and digest checks can scan history even though result sizes are bounded. No production workload, external receipt, approved purge period, legal hold inventory, deletion, deployment or independent security assessment is claimed.

## Local evidence, 18 December 2026

Linux, .NET SDK 10.0.405 and Docker 28.4.0. Tests used the pinned PostgreSQL 18 and SQL Server 2022 images, synthetic identities and disposable credentials.

- The persistence command in the [operator drill](../../docs/operations/audit-retention.md#rehearse-on-disposable-data) ran after build with `--no-build` and both scenarios passed. Both also passed after adding the incompatible-store check.
- The host command in that drill also included `MigratorConfigurationTests`, `MigratorStoreSelectionTests` and `AdministratorRegistrationInputTests`. All 53 cases passed. `dotnet test --project tests/architecture/IdentityPlatform.Architecture.Tests --no-build` passed all five cases.
- The persistence project's `--pre-enumerate-theories on --list-tests json` passed complete native inventory validation. The matrix expects 49 persistence cases per provider and 2,547 Host cases. The 17 local selection, evidence, coverage and mutation-tool suites passed 255 checks. `python3 scripts/check_code_quality.py` passed after naming the expected aggregate records. The PR workflow owns full coverage, mutation and browser checks.
- `python3 scripts/check-static-analysis.py --self-test` passed the full solution build with zero warnings or errors, whitespace and style checks, quality rules and all three seeded rejection controls.
