# Issuer capacity · [Scenarios](spec.md) · [Plan](plan.md) · [History](verification.md)

## Retained state · Scenario 1 · FR-01/02/03/09/12/17, NFR-02/03/05/10

- [x] T001 Establish verified workload bounds, admission rules, retained-state ownership and safe rollout constraints.
- [x] T002 Remove the per-exchange transfer of access-token history from managed request accounting.
- [x] T003 Separate machine token capacity from interactive quotas and reconcile the source-bound preflight.
- [x] T004 Exercise final-slot issuance, denial and independent interactive headroom on both providers.
- [x] T005 Verify retained machine history through credential and lifecycle changes on both providers.

## Admission · Scenario 2 · FR-01/02/03/09/12, NFR-04/05/08

- [x] T006 Implement bounded attempt reservations with one-use, window-local settlement and deterministic concurrency tests.
- [x] T007 Integrate settlement after verified machine commit and successful server publication and revise the admission bound.
- [x] T008 Challenge the real limiter with failed exchanges, other grants, successful exchanges and saturated peers.
- [x] T009 Verify pre-commit rollback, cancellation and lost replies after commit. Preserve committed tokens and audit without duplicate or delayed credit.

## Capacity verification · Scenario 3 · FR-09/17/21/24, NFR-02–05/08/11

- [x] T010 Budget warm-up, existing occupancy and independent peer traffic in the reference preflight.
- [x] T011 Check uneven routing, minute boundaries and competing traffic for the full schedule.
- [x] T012 Measure retained-state read costs against the native reference population on each engine.
- [x] T013 Review provider query plans, resource costs and remaining serialized work.
- [x] T014 Exercise paired exchanges and management reads with retained history and reconcile issued tokens and audit.
- [x] T015 Verify online withdrawal and unaffected authority under retained-state traffic.
- [x] T016 Rehearse overload, recovery and contended one-use grants on both providers.

## Operational decisions · Scenario 4 · FR-21/22/25, NFR-10–12/14

- [x] T017 Reassess the isolated migration producer, frozen inputs and exception deadline without extending the waiver.
- [x] T018 Publish operator guidance for occupancy monitoring, exhaustion, continuity and version rollback.
- [x] T019 Reconcile both engines against the approved reference topology, latency, error and enforcement gates.
- [x] T020 Publish the residual capacity assessment, evidence links and ordered next engineering work.
