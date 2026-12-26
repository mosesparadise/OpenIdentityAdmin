# Reference workload and measurement procedure

## Prepare each provider independently

Use a reviewed Release revision and locked dependencies. Record revision, runtime, engine build, migrations, OS, CPU, memory, storage and network layout. Use PostgreSQL 18 and SQL Server 2022 in separate runs. Each reference setup has **two application instances of 2 vCPUs and 4 GB each**, a **separate 4-vCPU, 16-GB database** and an independent load driver. Record placement and effective limits. Repeat on fresh stores with the same profile. Shared workers and co-hosted test processes provide diagnostic results only.

Populate 100,000 users and 5,000 applications. Use 10,000 nonredeemable token records and 990,000 synthetic audit events for one million historical records. Publish actual cardinalities, additional live fixture rows, storage use and any skew. Keep credential and session material out of the dataset. The [earlier audit drill](../../docs/operations/audit-workloads.md) measures a different component workload.

Record effective connection pooling, isolation, cryptographic algorithms, key sizes, token lifetimes, grant mix, admission policy and timeouts. Use real authentication, private TLS, normal hashing and signing, database-backed validation and audit. Keep key files, cookies and tokens private. Use only disposable test infrastructure. Do not send load to public or production hosts.

## Offer both streams concurrently

Warm the authenticated routes before measuring. Record warm-up separately and retain its effects on rate windows, state and storage. Spread offers evenly between the two instances. Each stream has its own monotonic schedule over the same half-open 1,800-second interval. A late response must never delay the next scheduled offer. Finish accounting for in-flight work under a bounded deadline.

| Stream | Operation | Offers/s | Offers in 30 minutes | Maximum unexpected errors |
| --- | --- | ---: | ---: | ---: |
| Management | Authenticated application catalogue page through BFF and Admin API | 20 | 36,000 | 35 |
| Exchange | Confidential machine client credentials at `/connect/token` for an assigned scope | 50 | 90,000 | 89 |

Use distinct synthetic identities for traffic and revocation controls. Stagger authenticated session replacement before expiry. Exclude interactive login and external mail/provider latency from the timed endpoints. Never stop the schedule to hide those costs. Keep management responses and token results subject to semantic validation. Refresh exchanges comprise 0% of the machine stream. Account for refresh concurrency separately.

Record offered, started, completed, successful and missed requests, actual throughput, concurrency, scheduled-to-completion and service latency. Use nearest-rank p50, p95 and p99. Require **p95 below 500 ms** and **unexpected errors below 0.1%** for each stream on each provider. Count transport failures, timeouts, throttling, capacity denials and malformed successes. Missing offers or unverifiable results invalidate evidence. Never drop samples or average providers together. Security failures block acceptance independently of rate.

## Check authority and availability

Observe successful access on both warm nodes under traffic. Establish a committed change and measure until the other node enforces it, within five seconds. Include disablement, revocation and permission changes. Keep a valid unaffected control. A timeout, naturally expired credential, rate denial, unrelated rejection or failed dependency cannot prove enforcement. Retain separate offline verifier lifetime and clock-skew bounds.

Measure monthly service availability against 99.9% with explicit observation gaps. Track process and database resource saturation, failure categories and recovery independently. A short load run cannot establish a monthly result.

## Known constraints

The [issuer policy](../../src/backend/IdentityPlatform.AuthServer/Features/Accounts/Shared/AccountPolicy.cs) and [fixed window](../../src/backend/IdentityPlatform.AuthServer/Features/Accounts/Shared/AccountProtection.cs) share 600 protected requests per minute per process across account, protocol and metadata traffic. Two processes sustain at most 20/s on average even if every permit goes to exchanges. Fixed-window boundaries can allow short bursts.

[Machine issuance](../../src/backend/IdentityPlatform.AuthServer/Features/Protocol/ManagedApplications/MachineIssuance.cs) checks a [shared native budget](../../src/persistence/IdentityPlatform.Infrastructure/Features/Identity/ManagedApplications/ManagedNativeBudget.cs) against the [20,000-token limit](../../src/persistence/IdentityPlatform.Infrastructure/Features/Identity/ManagedApplications/ManagedLoginRules.cs). At 50 successful exchanges/s, one new retained row per exchange would fill an empty budget in 400 seconds without cleanup. Count actual budget occupancy independently of the total historical row count. More clients cannot expand the shared budget.

Keep these controls intact. Report constraints before authorizing a long run. Do not restart nodes, purge state, remove checks or exclude denials to obtain a passing number. Any proposed change to security limits or the target needs separate review.
