# Issuer capacity implementation plan

[Scenarios](spec.md) · [Boundary review](bounds.md) · [Tasks](tasks.md) · [Verification](verification.md)

## Approach

Keep native storage under the current protocol transaction. Separate retained machine access tokens by immutable application profile and native type. Use bounded database projections without materializing the machine history. Preserve the managed request and live-request checks, administrator isolation, mutation locks and fresh reads before publication. No new table or migration is planned.

Keep admission in the AuthServer account protection pipeline. Reserve the existing attempt budget before expensive work. Only return that charge after the server verifies and commits a machine grant and successfully publishes its response. Cap total protected work independently and retain the shared concurrency limit. Use a monotonic clock for window identity and leave neither a delayed credit nor a queue across windows.

Check the arithmetic against reviewed sources. Reuse the paired native fixtures, fixed arrivals, per-stream schedules and both database profiles. Keep evidence synthetic and aggregate. Test the active changes through the normal full workflow, including browser, coverage, mutations, supply chain and mandatory provider jobs. Check documentation through the selected gate. Record failed and repeated attempts.

## Constitution and analysis

- [x] Preserve the approved scope, OpenIddict ownership, online decisions, browser isolation, audit atomicity, EF provider parity and source review. No management contract, UI, OAuth parameter, storage deletion or deployment change.
- [x] Each scenario has explicit success, denial and evidence criteria. Missing target infrastructure, business authority or measurements remain open.
- [x] Protect the new boundaries against mixed versions, stale counts, case folding, delayed responses, client-selected partitions and double credit. Test saturation and rollback with independent expected values.
- [x] Revisit source-bound preflight and native inventories whenever their inputs change. Review all substantive changes independently. Test, commit and verify the exact squash on main before the next task.

The principal residual risks are serialized issuance, repeated native credential verification and growing storage reads. Increasing a quota alone cannot demonstrate throughput. Measure time waiting for the governance lock separately from time holding it. At 50 exchanges per second a single serialized section has at most 20 ms per exchange before competing work. Retain the original measurements and treat any separate approval for reclamation, target changes or weakening controls as outside this plan.
