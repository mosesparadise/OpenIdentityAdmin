# M08-A investigation verification

The change implements the protected Platform read model. The [operator guide](../../docs/operations/audit-investigation.md) explains the contract, date boundaries, cursor and rollout. Authority comes from the [approved product requirements](../../docs/approved-v0.2/00-prd.md) and [management contract](../../docs/approved-v0.2/04-data-api-contracts.md).

| Task and requirement | Evidence | Expected behavior |
| --- | --- | --- |
| AU01 · FR-12 | UserDirectoryBrowserTests, AuditBrowserJourney, LocalDemoHostTests | A signed-in auditor can reach the shipped workspace, filter, move forward and back and clear the projection. Invalid IDs stay local. |
| AU02 · FR-11, NFR-08 | ProtectedDocumentHttpTests, ProtectedViewerBrowserTests, AuditContractJourney | API bearer and BFF cookie require the live audit grant. Swagger UI and Scalar consume permission-filtered documents. Losing authority removes access without a new login. |
| AU03 · FR-12 | AuditProjectionChecks, AuditContractJourney, browser contract compatibility tests | Closed field sets, safe actor and target IDs, derived correlation references and no private canaries. Reject mismatched or unsafe upstream records. |
| AU04 · NFR-03 | AuditContractJourney and AuditBrowserJourney | Inclusive start, exclusive end, bounded interval, case-sensitive labels, filter-bound continuation, tied timestamps and concurrent insertion. Both native GUID orders are exercised. |
| AU05 · NFR-02, NFR-09 | BrowserAuditMigrationTests, ConsentPolicyUpgradeTests, MigrationCompatibilityTests, WorkspacePresentation | Verify exact index deltas, prior history and rows across upgrade and rollback on PostgreSQL and SQL Server. Check both themes and widths of 320, 768 and 1280 CSS pixels. |

## Review and reproduction

Architecture and test review covered the provider seek, index witness, field allowlists and fixture enrollment. Security, API and UX review covered private registration and recovery selectors, session digests, server permission checks, the implicit time window, browser ID validation and changed filters. The regression journeys exercise these decisions.

Run the repository contract verification for the core partition, regenerate and check the admin UI, then run the provider compatibility and administrator scenarios above through the repository test harness. The compatibility suite requires the frozen producer and its manifest from `scripts/prepare_provider_baseline.py`. Browser evidence requires the test TLS identity and pinned engines.

The verification scope excludes separate session delivery records, production deployment, load qualification, outbox delivery, export and retention. The indexes support the query shape. The reference million-record workload remains an independent performance gate.

## Local evidence on 18 December 2026

- The solution rebuilt with zero warnings and errors after restoring the current provider fixture lock following the frozen producer run.
- The 8 selected database compatibility tests, 2 authenticated HTTP journeys, 4 local host tests, 5 architecture tests and 65 non-browser contract tests passed. The HTTP fixture subsequently gained stricter field and native ordering assertions for the final CI run.
- All five OpenAPI inventories compared successfully with the main branch at `cb72df2b`. Contract generation, 48 Node contract tests, the deterministic UI build, UI tests and 67 mutation-harness checks passed.

The pull request workflow supplies the final revision's browser, provider, coverage, mutation and acceptance evidence. Local checks do not replace these gates.
