# T001 · Where the issuer runs out of capacity

[Scenario 1](spec.md) · [Source-bound check](../../scripts/capacity/preflight.py) · [Reference dataset](../078-capacity-evidence/dataset.md)

## Baseline at eff428ce

The reference interval lasts 1,800 seconds. For each stream separately the maximum unexpected failures are the integer part of (offers − 1) / 1,000. The strict p95 limit is 500 ms for each stream.

| Stream | Offers | Maximum errors | Required successes |
| --- | ---: | ---: | ---: |
| Management reads at 20/s | 36,000 | 35 | 35,965 |
| Exchanges at 50/s | 90,000 | 89 | 89,911 |

An uninterrupted fixed minute window may overlap the interval at both ends. Two [issuers](../../src/backend/IdentityPlatform.AuthServer/Features/Accounts/Shared/AccountProtection.cs) therefore admit at most 2 × 31 × 600 = 37,200 protected requests even without other traffic. At least 52,711 more successful exchanges are needed. Alignment can reduce this ceiling.

The [population](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityApplications.cs) uses disabled device registrations. Its [history](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityHistory.cs) includes two revoked, expired access tokens per registration. All 10,000 rows count against one 20,000-row budget. Each [machine transaction](../../src/backend/IdentityPlatform.AuthServer/Features/Protocol/ManagedApplications/MachineIssuance.cs) adds one native token and one audit intent. With no other writes, the remaining 10,000 slots last at most 200 seconds at 50 successes/s. The smaller bound wins. Adding a replica cannot increase shared storage.

## Selected engineering bounds

| Boundary | Target and rationale | Fail closed |
| --- | --- | --- |
| Managed interactive and device history | Preserve 20,000 slots and independent 10,000 request, 128 live request and 2,000 authorization limits. Preserve separate administrator budgets. | Count malformed types and unexpected profile combinations conservatively. Keep native request matching independent of provider collation. |
| Managed machine access history | Allow 110,000 slots shared across both issuers. Count only canonical access tokens on secret or keyed machine profiles here. A five-minute warm-up at 50/s plus 90,000 offers uses 105,000 slots, leaving 5,000 for existing machine history and controls. | Count expired, revoked, disabled and retired history. Never sum free slots across pools. Check the exact delta and policy again before committing. No pruning or reuse of retained identifiers. |
| Protected work on each issuer | Bound all protected attempts at 1,800 per fixed minute. With even routing, 1,500 exchanges leave 300 permits for competing traffic. Keep the 16-request concurrency ceiling, no queue and current timeouts. | Reserve one of 600 uncredited attempts first. Failed, aborted, interactive, discovery and non-machine work cannot return it. A verified machine commit followed by successful server publication can return its own reservation at most once in the same window. No credit by path, supplied client ID, HTTP status or response contents. |

The [HTTP boundary](../../src/persistence/IdentityPlatform.Infrastructure/Features/ProtocolTransport/ProtocolHttpBoundary.cs) publishes after the transaction and final response checks. A pre-commit failure rolls back. After commit, preserve the token and audit even if cleanup, final validation or response transfer fails. Keep the attempt charged for observed cancellation or uncertain server publication. The server cannot attest to subsequent receipt by the client.

These are internal sizing choices for implementation and testing. Actual rates require measurement. At sustained target throughput even an empty machine pool lasts only 2,200 seconds. Repeated windows need additional capacity planning. No automatic deletion is safe merely because a token expires. The original [catalogue markers](../../src/persistence/IdentityPlatform.Infrastructure/Features/Applications/MachineTokenReferences.cs) protect names after reassignment. Preserve native history, audit and revocation evidence. Any disposal design must first establish the applicable retention, legal holds, reference protection, restore, concurrency and replay behavior.

## Rollout and measurement constraints

Old issuers account for machine tokens against the combined limit. Prevent mixed writers before enabling separate pools. Before rollback recheck combined occupancy against the old quota including all in-flight work. If unsafe, hold traffic and recover forward. Do not trim history to enable downgrade. No release or production change follows from this analysis.

Record initial counts in each pool, authorization occupancy and all warm-up writes before measurement. The intended topology is a separate driver, two Release instances with 2 vCPU and 4 GB each and one isolated 4 vCPU, 16 GB database per trial. Use 100,000 users, 5,000 applications and one million historical token and audit rows. Run PostgreSQL and SQL Server separately. Capture scheduled offers, p50/p95/p99 including dispatch delay, unexpected errors, pool and cryptographic settings, contention and five-second enforcement against both peers. Preserve ambiguous failures without resubmitting a one-use credential. Report any difference from the reference topology. No timing result follows from preflight.
