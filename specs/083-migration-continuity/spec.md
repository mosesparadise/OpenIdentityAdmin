# Migration continuity, verification reliability and issuer capacity

[Approved scope](../../docs/approval.md) · [A-008](../../docs/amendments/A-008-database-provider-plugins.md) · [Incoming priorities](../082-issuer-capacity/handoff.md) · [Plan](plan.md) · [Tasks](tasks.md)

## Scenarios and acceptance

1. **Maintain the historical upgrade check.** A maintainer can prepare the pre-provider implementation after 9 January 2027 with no exception for vulnerable packages. Keep the historical source and existing lock files intact. Record the separately serviced graph and require fresh native audit. Launch only the reviewed historical implementation. Compare the old and serviced observations on both engines, including EF writer versions, then prove that the current migrator preserves each existing record on the same physical database through two runs. A wrong graph, missing record or stale executable must fail. A-008, FR-21/22/25, NFR-01/02/11/12/14.
2. **Diagnose verification failures.** A developer can separate runner and build delays from readiness, authentication and assertion failures without disclosing secrets. Preserve failed attempts and control results. Exercise positive and negative cases with bounded deadlines. Keep the full required matrix, coverage, assertions and mutation expectations. FR-21/22/24, NFR-02/08/11/12/14.
3. **Reduce issuer work safely.** Under retained history, measure the cost of accounting and contention on each engine. Improve the hot path while preserving both pool counts, exact last-slot rejection, online authority checks, atomic audit, rollback and replay controls. Demonstrate any improvement against a matched baseline and report regressions. FR-01/02/03/09/12/17/21, NFR-02–05/08/11.
4. **Make a release decision.** A reviewer can trace each result to its revision and see unresolved availability, storage, retention and release gates. No short shared-worker trial establishes the reference workload. FR-21/25, NFR-04/05/07/10–14.

## Clarifications

The owner selected twenty sequential engineering items beginning with the fixture deadline. Keep the existing old-process compatibility contract. The dependency maintenance approval covers .NET 10 patches. Replacing the historical implementation with stored data or a current migrator, changing the approved service levels, extending a waiver, deleting history and deploying to production are outside this work. R1 remains internal.
