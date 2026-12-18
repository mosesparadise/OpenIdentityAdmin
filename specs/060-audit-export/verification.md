# Audit report verification

[Operator guide](../../docs/operations/audit-investigation.md) · [Delivery register](tasks.md) · [Approved requirements](../../docs/approved-v0.2/00-prd.md)

## Decisions

The report uses the current Platform journal and generated browser v1 operation. The operator starts with a normal 25-row search. Report and download each issue one read of up to 100 rows with the same filters and UTC bounds, starting from the newest match. Neither action automatically continues a cursor. The API and BFF retain their live permission and generation checks. This introduces no new endpoint, permission, stored report, third-party dependency or schema change. The existing documentation surfaces remain valid.

| Item | Control and evidence |
| --- | --- |
| AR01 | FR-12 and NFR-03. The audit module tests freeze the interval and check exact case-sensitive outcomes. AuditReportJourney.ExportAsync exercises 101 matches, a 100-event sample and a 75-event selection. |
| AR02 | FR-12 and NFR-09. AuditReportJourney.TraceAsync opens the report from page two, selects the earlier day and runs the existing presentation checks at 320, 768 and 1280 CSS pixels in both themes. |
| AR03 | FR-12. The trace journey follows the related reference from one event to a group of 26. Module tests check direct, related and unrelated records. |
| AR04 | FR-11 and NFR-08. ExportAsync reads a real JSON download and checks the envelope, ordered columns, omitted private values and truncation. DenyAsync checks that permission removal blocks download and clears visible results. |
| AR05 | NFR-08 and NFR-10. CSV contents are compared against every selected JSON event. Module tests reject spreadsheet prefixes, private IDs, unknown fields, expired results, mismatched samples, changed cursors and late completion. The test removes each downloaded copy. |

## Review dispositions

- Architecture review identified an in-memory draft lifetime issue. Editing now clears the report and cancels the outgoing read.
- UX review identified lost keyboard focus on native selects. Selection changes preserve focus and announce the count. Explicit trace and reset buttons return focus to the selection heading.
- Security and compliance review checked the live authority recheck, safe projection, CSV handling and the local file warning. A downloaded copy remains the operator's responsibility.
- Test review covered provider-specific ordering, test enrollment, deterministic expiry and cursor changes. The test runner checks the declared identities and coverage for both critical audit modules.

## Local evidence

The command `python3 scripts/verify_admin_ui.py` passed all 196 scenarios including the six audit cases on Node 24.19.0. It verified the shipped assets, exact test inventories, module coverage, the locked dependency graph and npm advisory checks. The audit client and report modules each reached 100% line, branch and function coverage for those tests. This number covers those modules only.

The browser matrix uses UserDirectoryBrowserTests and the ordinary administrator Aspire fixture. The pull request workflow supplies the exact revision's provider, Chromium, WebKit and acceptance results. Separate session audit records, raw operational logs, external delivery, policy enforcement for files outside the application and production load qualification are outside this change.

Both provider cases passed locally in headless Chromium with Playwright 1.63.0, including actual JSON and CSV downloads, the two-day linked-reference scenario, permission loss and the existing workspace accessibility checks. The first local solution analysis attempt timed out during the build while running the browser stack. An unchanged rerun built the solution with zero warnings or errors. The final browser suite adds explicit select-focus and row expansion assertions. Manual screen-reader review and user-managed file storage controls remain separate checks.

## CI regression in the issuer lock observer

The first workflow on `74f53f49` failed the PostgreSQL native-expiry case in `InteractionCapacityFaultTests`. A disposable PostgreSQL probe held an update lock, took an earlier activity snapshot, then started a second update on the same row. The earlier snapshot with the live blocker check classified the waiter as a read. A new statement outside the observation transaction correctly classified that same PID as an update while the lock remained held.

The test observer now confirms the same PostgreSQL runtime PID and blocker in a fresh statement before returning the actual command kind. A read still returns a read. The existing update assertions, deadlines, SQL Server observations and product code are unchanged. The two legacy allowances for the edited method were removed. Independent test review checked the read and update cases, cancellation and cleanup. A new complete workflow on the fixed revision is required.
