# Review and verification

- T001 · Architecture review confirmed the allowlist. Preserved the observed lifetime reason and grouped its two variants. Host dashboard, configuration and finding filters passed 57 cases. Code-quality checks passed. Independent test review identified the provider inventory and HTTP fixture paths.

- T002 · Reviewed exact key matching, grouping, URI construction and continuation binding. All eight dashboard tests passed including repeated, injected and cross-filter inputs.

- T003 · Reviewed retirement precedence and exact lease expiry. Nine dashboard tests passed including an interrupted first attempt and a retained prior result.

- T004 · Addressed read consistency review with a single query and ordinal lookahead. Checked rule binding, five-row history bound and alias rejection. Ten dashboard tests and code-quality controls passed. Engine translation follows in T005.

- T005 · SQL Server rejected a duplicated collated outer ORDER BY. Kept the ordinal SQL limit and sorted the bounded materialized window. Both real provider cases passed on rerun, plus 24 selection tests and native inventories of 58 per provider.

- T006 · Traced both API host setups and the Aspire fixture to the live configuration.read branch and original publication deadline. Thirteen dashboard tests passed, including malformed, duplicate and unauthenticated requests with no-store.

- T007 · Reviewed bounded upstream decoding and same-generation publication. Security review prompted rejection of a prior completion at or after a new lease deadline. Fourteen tests passed including that regression.

- T008 · Reviewed empty, stale and current revisions, exact lease expiry and clock rollback. Fifteen dashboard and nine existing lifecycle tests passed.

- T009 · Reviewed absence of nested saves and shared reconciliation. Both real providers rejected missing transactions, stale revisions and retired records. Saving then rolling back a new evaluation left neither job nor issues. Code-quality checks passed.

- T010 · Reviewed actor, target, generated correlation and fresh no-tracking comparison of persisted audit, schedule and history. Sixteen dashboard tests passed, including search, projection and rejection of untrusted identifiers.

- T011 · Security review confirmed single consumption and authority revalidation. Kept ambiguous first-insert races as 503 until rollback and refresh, without reclassifying arbitrary write failures. Seventeen dashboard tests and quality controls passed.

- T012 · Reviewed tag reconstruction and no-store handling. Twenty-two dashboard tests passed including missing, wildcard, cross-target, duplicate, unconfirmed and custom-rule requests.

- T013 · Reviewed shared proof and transport extraction. Withdrawal routes retain grant-purpose proof. The check uses application proof, reconstructs the exact request and validates the returned target. All 24 dashboard tests and quality controls passed.

- T014 · Two provider races and two Aspire HTTPS journeys passed without skips. Corrected the malformed JSON fixture to use a parseable unsafe callback. Review separated read-only and evaluate-only denials and moved the lease to the current instant. An overlapping harness startup hit disk limits and was discarded. The final isolated run covered both databases, injected audit failure, correction and stale replay.

- T015 · API review tightened numeric and reason schemas and clarified revision handling. Native generation, TypeScript generation and drift check, 48 compatibility tests and 72 contract tests passed including Chromium Scalar and Swagger UI. Local viewer prerequisites were the consumer bundle and existing trusted test certificate profile. No TLS override.

- T016 · Reviewed the three capability hints from the same live authorization snapshot and expiry clearing. No new session data or browser credentials. Regenerated both contracts. All 72 contract and 24 focused host tests, code quality and verify_admin_ui.py passed. Browser client module had 100% line, branch and function coverage.

- T017 · Reviewed query changes, focus reset, cursors and narrow-screen details. npm run build, check and test passed including invalid rows, expired observations and cursor binding.

- T018 · Reviewed fixed fragment destinations, including retired records, session admission and the exact target passed to fresh reads. UI build, type check and suite passed including destination permissions, fragment rejection and address cleanup.

- T019 · UX review improved target descriptions, dialog focus and ambiguous expiry, touch targets and retained success on failed refresh. UI build, check and test passed. All three dashboard modules reached 100% lines, branches and functions, including single-send controls.

- T020 · Reviewed browser focus, theme, permission switch, request count, operator guidance and inventory changes. Both Chromium journeys, static analysis, the architecture suite and the final checks below passed locally.

## Traceability and reproduction

| Scope | Independent checks |
| --- | --- |
| T001–T005 · FR-13, NFR-02/08 | Host DashboardTests and provider DashboardTests cover projection, keyset boundaries, rule identity, history, retirement and scheduling. |
| T006–T007 · FR-13, NFR-05/08 | DashboardHttpTests, DashboardTransport hostile observations and the existing authenticated application registration journey exercise live authority and no-store. |
| T008–T014 · FR-12/13, NFR-02/05/08 | DashboardTests.RequireWorkerRaceAsync, RequireRollbackAsync and DashboardHttpJourney run the staged and committed operations with stale, busy, rollback, replay and permission cases. |
| T015 · FR-13, NFR-08 | PermissionContractAssertions projects both native documents. Browser compatibility tests cover both headers, numeric fields and six reasons across five rules. |
| T016–T020 · FR-13, NFR-09/12 | AdministratorUiTests, health.test.mjs, DashboardBrowserJourney and ProtectedViewerBrowserTests exercise the shipped assets and reference UIs. |

Use SDK 10.0.405 and Node 24.19.0. Run the Host and Persistence projects with the Dashboard filter. In Administrator tests use the existing Given_GenuineHttpsSession_When_ApplicationCreatedThenRead and Given_AuthenticatedAdministrator_When_RegisteringPublicDevice scenarios. Use isolated disposable databases, the trusted HTTPS fixture and the pinned browser engines. Run the contract tests with IDENTITY_CONTRACT_OUTPUT set to the repository artifacts/contracts directory. Use the Admin.Contracts generate, check, test and bundle scripts and the Admin.Ui build, check and test scripts. The rendered viewer tests require the bundled consumer.

[PR #249 checks](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50563425600) cover the base tree only. All 155 jobs succeeded on attempt one for `fb03e64`. The squash tree at `19dd420` was identical. No deployment, worker activation, production performance, manual screen-reader assessment or certification is asserted here.

### Local evidence · 20 December 2026

- The final locked restore and solution build completed without warnings or errors. The static analysis self-test and all five architecture tests passed. Code-quality controls passed with the existing legacy baseline unchanged.
- Checked the 2,679-case Host inventory. The focused Host run passed all 107 selected cases covering the dashboard, configuration rules, lifecycle and administrator assets. Seventeen selection, evidence, coverage and mutation tool suites passed 257 tests.
- The real PostgreSQL and SQL Server provider tests and HTTPS fault journeys are recorded above. The final shipped Chromium device-registration journey passed once per engine with no skips. It includes a historical issue for the new registration, keyboard cancellation and confirmation, one conditional POST, resolution, read-only auditor access and links to details and audit evidence. Automated accessibility and reflow checks covered 320, 768 and 1280 pixels in light and dark themes. The [hosted browser matrix](../../scripts/browser_matrix.py) requires Chromium and WebKit on both providers. Under A-009, Firefox remains deferred until browser support and release acceptance.
- The full UI verifier checked deterministic assets, all registered test reports and 104 locked dependencies. Reviewed the bounded read with architecture and performance review. A single SQL statement avoids a second round trip for histories. It does not promise snapshot isolation across concurrent writes under locking read committed.
