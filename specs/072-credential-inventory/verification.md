# Item reviews and verification

- T001 · Reviewed FR-15, current bundle membership and the bounded public fields with architecture, security and test reviewers. Spec Kit prerequisites and Core build passed. No grant changes.

- T002 · Reviewed exclusive expiry and inclusive 30-day warning. All 20 selected Host cases passed including new exact-boundary assertions.

- T003 · Reviewed 3–17 row and per-purpose limits against IssuerCredentials, strict UTC age and uppercase digests. Both focused cases passed.

- T004 · Compared the DER and SPKI identifiers with independent fixture values. Excluded the active wrapper from the retained list. Three focused tests and code-quality controls passed after naming test constants.

- T005 · Reviewed Linux directory policy, exclusive creation, flush and atomic rename. Four focused cases passed, including exact public field names and retention after rejected replacement. Simplified the timestamp assertion for the next run.

- T006 · Reused PrivateStorage with a tighter 16 KiB ceiling, retained the global cap and shortened report expiry to snapshot freshness. Five focused tests passed, including duplicate fields, excess bytes, mode, issuer and clock rejection.

- T007 · Reviewed one-shot startup exclusion and lifetime ordering. All six focused tests passed, including an actual hosted publisher, no pre-start file and safe failure after directory loss.

- T008 · Traced ApiCurrentAccess through the existing source, session, profile and persisted grants. Seven tests passed including issuer path preservation and default Auditor and PlatformAdministrator membership.

- T009 · API review confirmed both host mappings, permission before storage and deadline enforcement. Ten focused cases passed including body, query, no-store and missing bearer checks.

- T010 · Reviewed upstream shape, deadlines at full precision and independent validity checks. Eleven focused cases passed, including forged labels, null rows and future time.

- T011 · Reviewed fixed target and browser generation checks. Fourteen focused tests passed including cross-site and both bare and populated query rejection.

- T012 · Reviewed fixture isolation and passing only the dedicated directory to the API. Real PostgreSQL and SQL Server journeys passed over HTTPS with the same credential through failure, denial and restoration. Code-quality checks passed after naming expectations and explaining the local wire helper.

- T013 · Checked exact path counts after adding one GET per surface. Four native document tests passed with positive and negative grant projections, closed schemas and visibility checks. Confirmed bounds and integer timestamps in the browser document.

- T014 · Reviewed additive generated schema and operation count. Fixed a shadowed test helper. Type checking, drift, 48 compatibility cases and all 72 local contract cases including Chromium Scalar and Swagger UI passed.

- T015 · Reviewed the generated contract client, strict row validation and fixed-origin fetch. TypeScript passed. Two registered UI cases covered 100% of lines, functions and branches in the inventory client.

- T016 · UX review covered isolated routing, responsive public identifiers and signed-out states. Built and verified seven deterministic assets, passed all UI suites and 28 Host asset cases. Authenticated navigation is a hint only. Data requires live permission.

- T017 · Reviewed independent local filters, labelled controls, reset and status announcements. All UI checks passed with full branch, line and function coverage of the inventory client and investigation modules.

- T018 · Reviewed clearing on refresh and expiry, retained-key guidance and future staged certificates expiring soon. UI verification passed for deterministic assets, all suites, 104 dependencies and full coverage of both new modules.

- T019 · Reviewed the shipped browser flow and applied solution whitespace and import formatting. Chromium passed on both providers, including filtered alerts, expanded identifiers during automated accessibility and theme checks, denial, clearing rows and successful refresh.

## Evidence map

| Tasks and controls | Checked behavior |
| --- | --- |
| T001–T004 · FR-15, NFR-05 | KeyInventoryTests and KeyInventoryProjectionTests check the exact date boundaries, public fingerprints and independent roles under overlap. |
| T005–T007 · FR-15, NFR-08 | KeyInventoryFileTests exercise strict private publication, rejected replacements, hostile files, startup and loss of the directory. |
| T008–T012 · FR-15, NFR-05 | KeyInventoryHttpTests, KeyInventoryTests and KeyInventoryHttpJourney cover admission and fresh persisted authority over HTTPS, with body, origin, label, expiry and outage controls. |
| T013–T014 · FR-15, NFR-08 | PermissionContractAssertions projects actual v1 documents with and without the grant. Admin.Contracts compatibility tests pin the approved wire fields. |
| T015–T019 · FR-15, NFR-09/12 | AdministratorUiTests, inventory.test.mjs and InventoryBrowserJourney cover exact assets, filtering, public data, alert scope, revoked access, keyboard, light and dark reflow and automated accessibility checks. |
| T020 · FR-15 | [Operator procedure](../../docs/operations/issuer-protection.md#inspect-issuer-keys-and-expiry) and [isolated reproduction](quickstart.md) document assumptions, recovery and independent evidence limits. |

Local scope includes SDK 10.0.405 and Node 24.19.0. The real HTTPS and Chromium journeys ran on PostgreSQL and SQL Server. Presentation checks exercised widths of 320, 768 and 1280 pixels with fingerprints expanded. WebKit belongs to the hosted matrix. Firefox remains deferred under A-009. Manual assistive-technology review, release acceptance, independent assessment, production deployment, certificate rotation and external notifications are outside this evidence.

## Final review

- T020 · Reviewed the reporting trust boundary, warning event 7201 and M09-A handoff. Switched to the standard logging delegate after CA1848. Locked restore and solution build passed without warnings or errors. Static analysis self-test, formatting, code quality, 5 architecture cases, 85 focused Host cases from 2694 discovered and 185 automation tests passed.
