# Audit forwarding verification

[Specification](spec.md) · [Implementation plan](plan.md) · [Tasks](tasks.md) · [Protocol and recovery](../../docs/operations/audit-forwarding.md)

## Evidence by task

| Task | Observable check |
| --- | --- |
| AF01 · FR-12, NFR-08 | Host `Given_StagingLimits` fixes the address and digest independently. `Given_ReceiptStatus` and `Given_AmbiguousValidator` distinguish authenticated status and a unique strong tag from redirects, weak or repeated tags and mismatched operations. Persistence `RequireIsolationAsync` uses different leaves signed by the same authority for each negative control. Neither attempt may reach a handler. |
| AF02 · FR-12, NFR-02/03 | `Given_AcknowledgedPages` seeds 129 completed Platform receipts and a pending row. Damage to item 128 blocks the entire first batch. Restoration allows exactly 128 writes and leaves the following item for a separate page. A read-only probe cannot write. Cancellation and an empty page cannot claim delivery. Browser and Ticket deliberately reuse a Platform ID. The received files must match the original redacted bytes. |
| AF03 · FR-12, NFR-06 | `RequireRestartAsync` opens a new receiver against the same private directory. Both reconciliation and ordinary forwarding confirm a retained file with zero writes. Concurrent identical PUTs produce one file. A different stored journal with a matching digest still conflicts. Conflicting bytes survive a direct PUT and a subsequent probe unchanged. |
| AF04 · FR-12, NFR-06 | `Given_UncertainDelivery` checks the number of probes and writes for refusal, backpressure, temporary outage, redirects, lost replies, absent and incorrect validators. A post-commit disconnect requires three requests with only one write. A retry after a temporary pre-commit failure requires four requests with two writes. `Given_ReceiverDelay` rejects immediate replay even for malformed Retry-After. |
| AF05 · NFR-02/08 | Both provider theories run against real stores and independent HTTPS receivers. The first compares database snapshots before and after, rejects a wrong journal and checks received files for synthetic private values. The runbook covers operator recovery, limits and production approvals. |

## Review dispositions

- Architecture review raised receiver backpressure and deep-page costs. An explicit delay now defers the pass. The guide limits reconciliation to stable views and records offset costs.
- Security and test reviewers identified that a matching file name alone cannot establish journal membership. The receiver now verifies the stored version, journal, event key and canonical shape before returning a tag. A regression supplies matching bytes with the wrong journal. Route keys must be uppercase 64-character hex and are decoded and re-encoded before storage lookup. No analyzer exception was added.
- Test review added total request counts in addition to write counts, a check that conflict prevents replay, and independent boundary cases. The reviewers accepted the changes by inspection.

The [ASVS 5.0.0 catalogue](../../docs/assurance/asvs-5.0.0.csv) mappings V12.1.3, V12.3.2 and V16.4.2 concern peer authentication, server validation and log protection. The drill provides limited technical evidence. Certificate revocation (V12.1.4), trust administration, production custody, independent review and workload measurements remain open. The certificate exchange is confined to synthetic collector traffic. It changes no OAuth client authentication, token binding, browser UI or management endpoint.

## Local checks on 19 December 2026

Linux x64, .NET 10.0.405, Docker 28.4.0 and the pinned PostgreSQL 18 and SQL Server 2022 fixtures. All data and TLS keys were synthetic and disposable.

- Native persistence discovery matched all 106 reviewed records, including two new cases per provider. The selection matrix requires 53 persistence cases per provider and 2,598 Host cases. The 17 selection, coverage, evidence and mutation tooling suites passed 257 checks.
- All 110 focused Host cases passed without skips. This includes the 16 forwarding cases, existing audit integrity, delivery, signed evidence and retention checks, Migrator configuration, store selection and registration inputs.
- `dotnet test --project tests/persistence/IdentityPlatform.Persistence.Tests --no-build --no-restore --parallel none` with class filters for AuditForwardingTests, AuditDeliveryTests, AuditIntegrityTests, AuditEvidenceTests and AuditRetentionTests passed 14 scenarios without skips across both providers. This included the revised request counts and mismatched stored journal control.
- The full solution build succeeded with zero warnings and errors. All five architecture tests passed. The staged source passed Gitleaks 8.30.1 with no exclusions added.
- Native Host discovery found exactly 2,598 tests. After removing an unused receiver import, `python3 scripts/check-static-analysis.py --self-test` passed the build, formatting, style and quality gates and rejected all three seeded defects.

## Administrator coverage scheduling

The [SQL Server Accounts job on main](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50503628786/job/155832260878) passed 58 Authentication and 48 Administration tests in sequence. The shared 20-minute step expired before it produced coverage. The two existing groups now run in separate jobs on each provider. Process and step deadlines, coverage floors and browser selection are unchanged. The gate requires all 126 reports.

Native discovery matched all 3,303 administrator records. On each provider the two filters were disjoint and their union exactly matched the previous 106 non-browser Accounts cases. The [selection tests](../../scripts/test_administrator_selection.py) check the default invocation, all four workflow entries and rejection of conflicting options. Browser matrix, CI scope and provisioning suites passed another 28 checks.
