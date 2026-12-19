# M08-A · Representative audit workloads

[Approved PRD](../../docs/approved-v0.2/00-prd.md) · [Approval](../../docs/approval.md) · [Roadmap](../../docs/roadmap.md)

As an operator I need reproducible data on where audit investigations and recovery spend time on each supported engine. A short, isolated run must expose missing work and contention even if every timed operation is fast.

1. **AW01** · FR-12, NFR-02/03/08. Use only disposable native databases, deterministic synthetic distributions, a fixed clock, private temporary roots and an authenticated local collector. Run a bounded profile in CI and a larger explicit local profile. Retain counts and timings only.
2. **AW02** · FR-12, NFR-03/04. Measure real first, filtered and cursor page reads separately after warm-up. Require exact cardinality, filtering and continuation across timestamp ties. Include a million-row Platform journal in the larger profile.
3. **AW03** · FR-12, NFR-06. Race independent delivery workers and observe recovery after an abandoned lease. Prove complete durable delivery across Platform, Browser and Ticket without early takeover or duplicated work.
4. **AW04** · FR-12, NFR-06/08. Verify stable full sweeps, forward every acknowledged page and reconcile against a restarted receiver. Prove complete confirmation with no repeat writes.
5. **AW05** · NFR-03/04. Publish reproducible commands, sanitized samples, observed throughput, latency distribution, resource scope, failures and explicit limits for both providers.

## Clarifications

The [reference setup](../../docs/approved-v0.2/00-prd.md) remains an M09-C gate. This slice measures component operations. It grants no permission to send real data, change retention, enable a collector or certify capacity. A measured correctness failure must fail the run. No absolute timing threshold on shared CI.
