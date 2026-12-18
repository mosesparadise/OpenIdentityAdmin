# Administrator session audit verification

[Operator guide](../../docs/operations/audit-investigation.md) · [Delivery register](tasks.md) · [Approved requirements](../../docs/approved-v0.2/00-prd.md)

## Scope and evidence

The platform journal remains the default. Each session query reads one journal and returns an independent page. A committed denial records a denied sign-in. Neither session journal provides a reliable initiating actor. The public projection excludes account and session identifiers, revision, generation, digest, protected ticket, original correlation ID and private bindings.

| Item | Control | Regression evidence |
| --- | --- | --- |
| SA01 | FR-11, NFR-08. Check current authority around the session read, preserve the earliest expiry and confirm the same browser generation. | ProtectedDocumentHttpTests changes persisted grants and revokes the source session. SessionAuditProbe removes the grant during an actual SQL read, checks that publication fails and counts queries on a second denied request. |
| SA02 | FR-12. Show approved browser actions and derived references only. | SessionAuditJourney seeds authenticated bindings and boundary decoys. It checks the exact response fields, no-store caching, cross-store reference derivation, denied-login filtering and invalid requests. |
| SA03 | FR-12. Expose committed mutations without ticket or actor details. | SessionAuditJourney checks tied creation and renewal rows, exact action filtering, null IDs, no digest and a reference derived independently from the stored correlation. |
| SA04 | NFR-02, NFR-03. Bound reads and keep ordering and seek on the same engine. | BrowserAuditMigrationTests compares physical rows and migration histories across repeated upgrades. MigrationCompatibilityTests verifies physical index metadata against a frozen predecessor. SessionAuditJourney checks native ties, one-tick separation and cursor reuse across journals and filters. These checks do not establish throughput at the reference workload. |
| SA05 | FR-12, NFR-09. Expose only authorized operations and keep reports and exports in the selected journal. | ProtectedViewerBrowserTests exercises Swagger UI and Scalar. UserDirectoryBrowserTests visits both journals and switches out of a populated report. The audit module suite checks sub-millisecond order, source matching, scope on download, expiry, redaction and export safety. |

## Review dispositions

- Architecture and security review confirmed the separate database owners and identified the need to prove revocation during a read. The BFF test interceptor now exercises this race.
- Test review prompted populated ticket upgrade evidence, tied ticket pagination, exact response fields, independent correlation hashing and a check for an actual event inside the report.
- Contract and UX review prompted journal-specific date guidance and validation of all seven fractional digits. Contract comparison detected a text length on numeric page size. The schema now applies text bounds only to string filters.

## Local verification

- Eight migration and compatibility cases passed on real PostgreSQL and SQL Server. Six HTTPS and Chromium cases passed across both providers, including the protected documentation, mid-read revocation and audit workspace scenarios. No case was skipped.
- All 65 selected non-browser contract tests and 48 generated-client tests passed. Regeneration and comparison against the five contracts at `7ee4091` passed. Native entry point exports were repeatable.
- Full UI verification passed including seven audit module tests, deterministic assets and the dependency audit. The audit client and report modules each achieved 100% line, branch and function coverage in the module suite.
- Five architecture tests, four local host tests and 67 mutation harness controls passed. The harness checks are separate from the CI mutation run.

## Limits

This delivery adds two Sessions indexes and no data backfill. It does not combine journals into a single timeline or introduce external delivery, retention, tamper evidence or production workload claims. Downloaded files remain subject to operator controls.
