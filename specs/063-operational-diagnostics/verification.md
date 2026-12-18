# Operational diagnostics verification

[Spec](spec.md) · [Register](tasks.md) · [Operator drill](../../docs/operations/queue-diagnostics.md)

## Traceability

| Task | Scenario and witness |
| --- | --- |
| OD01 · FR-12, NFR-08 | `QueueDiagnosticsTests.Given_QueueOwners` flushes real Worker and BFF meter registrations into an in-memory exporter. Four configurations check stream names, labels, values and isolation from a canary meter. `AuditDeliveryConfigurationTests.Given_DeliveryConfiguration` checks hosted services and their context types. |
| OD02 · FR-12, NFR-02 | `OperationalDiagnosticsTests.Given_MixedQueues` verifies future Browser probes, overdue and due Ticket work and completed receipts. `AuditDeliveryTests.Given_SeparateJournals` checks outstanding Platform work through backoff and recovery. |
| OD03 · NFR-02/07 | `Given_MixedQueues` reads both grant states and deletion queues, including an older terminal row, exactly 64 and 65 runnable grants, future timestamps and a completed deletion receipt that must survive the read. The sampler reuses no command path. |
| OD04 · FR-12, NFR-06/08 | `QueueDiagnosticsTests.Given_DelayedWork` checks the five-minute threshold, third failed sample, retained last value and distinct recovery transitions. `Given_MissingStore` starts and stops a real hosted sampler. `Given_BrokenLogSink` and `Given_BrokenListener` exercise synchronous subscriber failures. |
| OD05 · NFR-06 | `AuditDeliveryTests.Given_SeparateJournals` exercises a private conflicting file, six failed claims, an independent handoff, hourly recovery, real session hosting and cancellation on each provider. `DeliveryMeasurements` requires five scheduled retries, one slow retry, two Platform and two session confirmations. `Given_CompetingDispatchers` retains the stale-owner and lost-acknowledgement regression. |

## Review dispositions

Architecture and performance/security reviews identified synchronous meter callbacks as a risk to processing. Counter publication now contains callback exceptions. The sampler projects only ordered timestamps on indexed states. An account processor read would also prune receipts, and a deletion worker's final page can be empty before it wraps. Independent probes avoid both effects.

Test review identified a shutdown race between visibility of a committed receipt and recording its confirmation. The drill now waits for both session measurements and both database confirmations under the same deadline. Tests also check sampler registration independently of the meter. Alert writes are isolated from the host and the last observation survives unavailable samples.

## Scope

These tests use synthetic identities and disposable stores. There are no HTTP, browser, authorization, migration or retention changes. Counts are local observations with bounded reads. Review actual execution plans, capacity and collector routing on deployment infrastructure. No external notification, production recovery time, availability objective or independent assessment is claimed.

## Local evidence, 18 December 2026

- .NET SDK 10.0.405, Docker 28.4.0, Linux, repository-pinned PostgreSQL 18 and SQL Server 2022 images. The [drill commands](../../docs/operations/queue-diagnostics.md#rehearse-with-disposable-infrastructure) ran after build with `--no-build`. All six persistence cases passed. All 16 focused host cases passed including four additional `LocalDemoHostTests`. The new throwing-logger test failed against the earlier infrastructure build and passed after rebuilding with alert isolation. All five architecture cases passed via `dotnet test --project tests/architecture/IdentityPlatform.Architecture.Tests --no-build`.
- The persistence project's `--pre-enumerate-theories on --list-tests json` passed `require_native_inventory` with complete matching. The matrix now requires 48 persistence cases per provider and 2,532 Host cases. The 16 selection, evidence and coverage script suites passed 188 checks. `python3 scripts/test_mutations.py` passed 67 tooling checks. The PR workflow owns the complete test, coverage and mutation gates.
- `dotnet build IdentityPlatform.slnx --no-restore --nologo --disable-build-servers -m:1` passed with zero warnings and errors. `python3 scripts/check_code_quality.py` passed. The full style check found one import-order issue in the audit fixture. The import block was reordered and the solution rebuilt cleanly.
