# Evidence verification

[Specification](spec.md) · [Plan](plan.md) · [Tasks](tasks.md) · [Operator procedure](../../docs/operations/audit-evidence.md)

## Scope and scenarios

| Work | Test and expected observation |
| --- | --- |
| IE01 · FR-12, NFR-08 | Host `AuditEvidenceTests.Given_OpenSslFixture` fixes a single framed receipt, three literal document bytes, an independently computed SHA-256 value, the exact record and an OpenSSL signature. A changed delimiter, newline, metadata representation or provider breaks the fixture. |
| IE02 · FR-12, NFR-02/03 | Persistence `AuditEvidenceTests.Given_SignedEvidence` publishes 129 Browser files. `RequireFirstBatchAsync` changes the first receipt revision. `ChangeAsync` alters the last source, then its file, delivery timestamp and receipt membership. Both batches must affect the result. Empty and incomplete captures return only expected aggregate diagnostics. |
| IE03 · FR-12, NFR-08 | Host `Given_InvalidEvidence`, `Given_UnapprovedSigner`, `Given_ExcessiveInput`, `Given_CommandReload` and `Given_EvidenceSettings` reject malformed or missing evidence, wrong curve, key suffixes, oversized fields, mixed commands, accidental upgrades and attempts to provision roles. |
| IE04 · NFR-02/06 | The real Migrator runs against each provider with the other store's connection unusable. A disposable signer stays outside the child. The signed record matches before modification. A different snapshot or new public key cannot authorize it. After simultaneous edits, local comparison succeeds but independent verification exits 7. Restoring the originals restores the match. Before/after database snapshots and file assertions check preservation. |
| IE05 · NFR-06/08 | The [runbook](../../docs/operations/audit-evidence.md) separates backup, custody and investigation. The shell drill checks LF preservation. Historical keys, capture schedule, sequence gaps, compromise response, retention and approval decisions remain with deployment owners. |

## Review and limits

Architecture and security review identified a reload between selection and service registration. Before correction, `Given_CommandReload` and `Given_EvidenceSettings` failed because no exception was thrown. Registration and dispatch now share the frozen command. Supplying evidence settings without an evidence operation fails closed. Both reviewers accepted the correction. Test review prompted exact negative output checks, restoration of the integrity fixture's setup alias and the first-batch mutation.

This contributes to the [ASVS 5.0.0 V16.4.2 assessment](../../docs/assurance/controls.csv). It cannot prevent unauthorized changes or prove control effectiveness. No production custody, retention decision, continuous monitoring, performance target, recovery time or external assurance is claimed. The capacity bound follows the million-row reference dataset. The test uses two batches and does not benchmark that limit or simulate live writes to a frozen copy.

## Local execution on 19 December 2026

Linux x64, .NET 10.0.405, OpenSSL 3.5.7, Docker 28.4.0, pinned PostgreSQL 18 and SQL Server 2022 images. All records and signing credentials were disposable.

- The focused Host run included evidence, integrity, delivery and retention configuration, Migrator configuration and store selection, administrator registration input and introspection registration. All 94 cases passed with no skips. The independently generated OpenSSL fixture passed. The runbook's offline signing and input checks accepted the exact record and rejected an extra LF.
- Native persistence discovery matched the 102 reviewed identities. The matrix requires 51 persistence cases per provider and 2,582 Host cases. The 17 selection, coverage, evidence and mutation tooling suites passed 255 checks.
- The full solution build completed with zero warnings and errors. All five architecture cases passed. `python3 scripts/check-static-analysis.py --self-test` passed build, whitespace, style and code-quality checks and rejected the three seeded defects.
- After rebuilding the persistence assembly, `dotnet test --project tests/persistence/IdentityPlatform.Persistence.Tests --no-build --no-restore --parallel none --filter-class '*AuditEvidenceTests' --filter-class '*AuditIntegrityTests' --filter-class '*AuditDeliveryTests' --filter-class '*AuditRetentionTests'` passed all ten scenarios with no skips across both database providers. This includes first-batch revision changes and last-batch coordinated edits.

## Post-merge browser regression

The [separate main run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50483140082/job/155789389116) observed HTTP 200 while waiting for HTTP 403 in `RoleDirectoryBrowserJourney.RequireDeniedAsync` on PostgreSQL Chromium. The old predicate accepted any response from the role collection. Returning from the denied creation form triggers a GET in `RolesWorkspace` before `RoleDirectoryPaging` removes the read grant. The previous test could observe this earlier response while waiting for the reload. The log alone cannot identify which request returned 200.

The browser helper now observes the authorized GET and waits for the table before withdrawing access. The subsequent reload must independently return 403, display the restricted heading and remove the table. This changes only the test. The product's permission checks, timeouts, browser matrix and assertion requirements remain in place.
