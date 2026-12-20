# M08-B configuration dashboard

[Specification](spec.md) · [Plan](plan.md) · [Verification](verification.md)

## US1 · Inspect durable health

- [x] T001 Define and enforce the public rule vocabulary in Core/Features/ConfigurationHealth.
- [x] T002 Validate filtering and seek continuation in DashboardQuery.cs.
- [x] T003 Classify evaluation freshness, interrupted work and retirement in DashboardStatus.cs.
- [x] T004 Project bounded application and issue history in DashboardReader.cs.
- [x] T005 Exercise paging, state and rule filters on both engines in DashboardTests.cs.
- [x] T006 Authorize the v1 health read in Admin.Api/Features/ConfigurationHealth.
- [x] T007 Validate upstream pages and expose the generation-bound BFF read in Admin.Bff/Features/ConfigurationHealth.

## US2 · Check a correction

- [x] T008 Fence interactive checks against scheduled ownership in ConfigurationJob.cs.
- [ ] T009 Reconcile a targeted check under the caller transaction in ConfigurationEvaluation.cs.
- [ ] T010 Record and investigate a finite evaluation event in Core/Features/Audit and Infrastructure.
- [ ] T011 Enforce current grants and recent MFA for the Admin.Api evaluation operation.
- [ ] T012 Expose the conditional Admin API check with finite failures in ConfigurationEndpoint.cs.
- [ ] T013 Protect the browser check with CSRF and a single downstream write in the BFF.
- [ ] T014 Verify conflicts, rollback and success on both providers in the provider test suite.
- [ ] T015 Publish the two versioned OpenAPI surfaces and regenerate Admin.Ui/generated.

## US3 · Investigate in the console

- [ ] T016 Add permission-aware dashboard navigation and live results to Admin.Ui/Features.
- [ ] T017 Add search, health filters, continuation and accessible finding history.
- [ ] T018 Open permitted application and audit investigations from a result.
- [ ] T019 Confirm, perform and refresh a single evaluation in the browser.
- [ ] T020 Verify the end-to-end journey and document operations in docs/operations/configuration-health.md.
