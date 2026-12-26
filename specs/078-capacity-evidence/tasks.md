# M09-C · [Specification](spec.md) · [Plan](plan.md) · [Evidence](verification.md)

## Reference conditions · NFR-02/03/04/11

- [x] T001 Publish the reference workload, measurement boundaries and known capacity constraints.
- [x] T002 Check the reference demand against the actual issuer admission and stored-token limits.
- [x] T003 Validate hardware, isolation, provider and candidate metadata before comparing results.

## Native datasets · FR-01/12/17, NFR-02/03/08

- [x] T004 Populate and verify a bounded synthetic user population on both providers.
- [x] T005 Populate application registrations with consistent catalogue and reservation state.
- [ ] T006 Seed and validate historical token and audit rows without usable credentials.
- [ ] T007 Run the dataset checks and record cardinalities, storage and query evidence per engine.

## Measurement · NFR-03/04/08/11

- [ ] T008 Implement fixed arrivals and independent warm-up and measurement windows.
- [ ] T009 Account for bounded concurrency, missed starts, cancellation and single-attempt outcomes.
- [ ] T010 Compute per-stream latency, throughput and strict error thresholds.
- [ ] T011 Collect bounded resource and runtime observations without private request data.

## Authenticated traffic · FR-01/03/05/09/10/11, NFR-02/04/05/08

- [ ] T012 Exercise authenticated application reads through the browser backend and management API.
- [ ] T013 Exercise native client-credentials token exchanges and verify issued authority.
- [ ] T014 Exercise simultaneous traffic, overload and recovery without obscuring capacity denials.
- [ ] T015 Measure committed disablement and revocation across warm peers with an unaffected control.
- [ ] T016 Check current permissions after a committed change under concurrent reads.
- [ ] T017 Exercise authentication concurrency and replay safeguards under background traffic.

## Operational evidence · FR-17/18, NFR-02/03/04/05/07/08/11

- [ ] T018 Evaluate monthly availability with explicit gaps and downtime budgets.
- [ ] T019 Validate and compare sanitized evidence from both provider runs.
- [ ] T020 Rehearse the integrated workload, publish provider findings and reconcile remaining capacity decisions.
