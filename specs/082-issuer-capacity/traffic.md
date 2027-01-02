# Traffic with retained history

[Setup](../078-capacity-evidence/quickstart.md#exercise-authenticated-reads) · [Read costs](measurements.md) · [Verification](verification.md)

## T014 · Two authenticated routes on each database

Each disposable lease started with 100,000 disabled users, 5,000 disabled device registrations and policies, 10,000 expired and revoked device access tokens and 990,000 historical audit intents. The operator, live clients and their authority records were added after that check. Two in-process HTTPS browser backends and two APIs shared one authority store. Browser requests carried cookies. Two independent issuers shared one canonical issuer identity, keys and persistent authority. Machine traffic used a confidential client, HTTP Basic and a single assigned API scope. Only client credentials exchanges were measured. The test verified a wrong credential was denied before timing exchanges.

The [driver](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityTrafficTests.cs) offered one request per second per active stream for two seconds of warm-up followed by two measured seconds. Each stream alternated peers in each phase. The mixed run required actual overlap. The driver could hold eight outstanding operations and imposed a ten-second deadline. SQL Server and PostgreSQL ran separately on the shared worker described in the [accounting measurements](measurements.md). The full population changes storage work. This short, low-rate schedule cannot establish reference performance.

### Scheduled and service times in milliseconds

Each row covers two measured offers, both successful in the measurement window. With two observations, nearest-rank p50 is the smaller value and p95 and p99 both equal the larger. Scheduled latency includes dispatch delay. Service latency starts at dispatch.

| Engine | Stage | Stream | Scheduled p50 | Scheduled p95 and p99 | Service p95 |
| --- | --- | --- | ---: | ---: | ---: |
| PostgreSQL | Alone | Catalogue | 348.391 | 356.426 | 355.094 |
| PostgreSQL | Alone | Machine | 175.494 | 178.208 | 175.919 |
| PostgreSQL | Mixed | Catalogue | 359.820 | 409.033 | 406.485 |
| PostgreSQL | Mixed | Machine | 459.216 | 503.018 | 500.975 |
| SQL Server | Alone | Catalogue | 113.208 | 115.352 | 111.757 |
| SQL Server | Alone | Machine | 274.888 | 315.254 | 313.083 |
| SQL Server | Mixed | Catalogue | 146.489 | 193.133 | 191.890 |
| SQL Server | Mixed | Machine | 296.210 | 339.393 | 338.131 |

Both mixed stages reached two concurrent operations. The PostgreSQL mixed exchange missed the strict 500 ms threshold even at this low rate. The successful observations on SQL Server cannot establish a sustained rate or a deployment percentile. The [accounting observations](measurements.md) show a cost inside the shared lock. These traffic timings cannot isolate the contribution of that cost.

### Reconciliation

The catalogue-only stage caused no token requests. The [machine probe](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityMachine.cs) verified two exchanges per issuer in each stage, including warm-up. After the standalone stage it matched four distinct validated responses to four native tokens and four accepted issuance audits. The mixed stage increased each count to eight. On every check it reconciled original token timestamps, the application subject, scope, audience and revision markers, absence of a user grant and the complete set of issuance audit IDs retained from earlier stages. Audit events identify the application. The count and ID checks do not imply an individual audit-to-token foreign key.

After all stages the [history verifier](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityHistory.cs) found the same 10,000 revoked token IDs, applications and subjects. The original accounts remained disabled. The disabled device policies still matched the 5,000 applications. All 990,000 historical intents reconciled by actor and target frequencies, event shape and time bounds. The verifier kept its ID snapshot in memory only. The traffic report exported five aggregate counts.

| Provider | Private population test receipt SHA-256 |
| --- | --- |
| PostgreSQL 18.6 | `ae3241bc5a73b45c22c88bbfa9699bc14170af5122d4c4828c4972119bb78e56` |
| SQL Server 16.0.4295 | `8fa090e66b93f89ebee10bb5650201cea1f7cd790055a5c579e664c508de975e` |

These digests identify the local TRX bytes. They provide no external attestation. Keep the original reports private.

## T015 · Online withdrawal with both peers warm

Each change ran during twelve authenticated catalogue reads offered one second apart. Both routes completed a successful read before each action. Each also began a successful read after the action and its timed checks. This establishes continued access around the change. It does not establish lock contention at the instant of commit.

The [observer](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityCommit.cs) timestamps the native committed transaction callback for the matching audit target and action. The interval ends after the successful mutation response and the last required online decision on both peers. It excludes work before that callback and the subsequent post-drain checks. The callback can follow the database commit. The deployment still needs measurements against its own commit and enforcement clocks.

| Observed interval in ms | PostgreSQL | SQL Server |
| --- | ---: | ---: |
| Revoke one target token | 304.340 | 287.555 |
| Disable the target application | 300.015 | 298.033 |
| Remove Auditor directory permission | 181.331 | 240.838 |

All six observations met the five-second bound in this paired diagnostic. Each is a single trial on the retained population. Each provider completed all 36 background reads.

- [Revocation](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityWithdrawal.cs) made the first credential inactive on both issuers. The sibling issued on the second peer and the separate application stayed active.
- Disablement made both target credentials inactive and both new target exchanges returned 401 with `invalid_client`. The two initial target tokens and two issuance audit records remained. Online authorization rejected the sibling even though its native status was still valid. Both issuers continued to accept the original control credential.
- [Permission removal](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityPermission.cs) changed both Auditor directory reads to the expected 403 while the operator still read the same user and the Auditor retained catalogue access. The session, source session, access expiry and observed token request count were unchanged.

After each schedule drained the same decisions held on both peers. The affected and control machine credentials had more than five seconds of signed lifetime remaining when checked. Each issuer issued a new control token after disablement, and the other peer accepted it through authenticated introspection. These online decisions do not change the lifetime of offline signature validation.

The private population receipt SHA-256 values are `4deb5acdfbb722f106be53795678c7a4a522100b18b6ad7465a33988a6ddda3f` for PostgreSQL and `180040687f5d69c694f4f7ca68fa41b82f1811b1fdac7f528ca29ce72f7d765e` for SQL Server.

## T016 · Overload, recovery and concurrent grants

Ran [all three fixtures together](../078-capacity-evidence/quickstart.md#rehearse-both-engines-and-retain-the-evidence) on each store with the population override. The six disposable leases agreed on the full historical profile before the active ceremonies and on retained counts afterwards. The traffic and replay tests also verified the original revoked token bindings. Their histories are independent. No one-use grants were included in the machine exchange rate.

### Issuer saturation

Each warm-up and measurement phase offered one authenticated read and one exchange to each peer. During overload all 16 slots on the primary were occupied deliberately. That issuer returned its exact non-cacheable 429 twice, once per phase. All four reads and both peer exchanges succeeded. All eight recovery offers succeeded after release on the same hosts and credentials. Per provider the successful exchanges and matching native token and audit counts rose from eight after mixed traffic to ten after overload and fourteen after recovery. Neither refusal added an issuance event.

| Engine | Stage | Measured read p95 in ms | Measured exchange p95 in ms | Measured exchange errors / offers |
| --- | --- | ---: | ---: | ---: |
| PostgreSQL | Overload | 353.451 | 436.594 | 1 / 2 |
| PostgreSQL | Recovery | 313.546 | 434.811 | 0 / 2 |
| SQL Server | Overload | 88.027 | 236.155 | 1 / 2 |
| SQL Server | Recovery | 110.409 | 269.217 | 0 / 2 |

These are scheduled latencies and the higher of two samples in each cell. The overload percentile includes the fast refusal. In this fresh run mixed exchange p95 was 234.080 ms for PostgreSQL and 338.796 ms for SQL Server. Preserve the earlier 503.018 ms PostgreSQL observation. Variation across short samples cannot establish the sustained target or the natural onset of saturation.

### Contended one-use credentials

The [replay fixture](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityReplayTests.cs) observed a real authenticated management query and both issuer commands waiting behind one governance lock before releasing it. Twelve authenticated reads succeeded around each contest per store.

| Engine | Grant | Competing requests | Published | Unavailable (503) | Invalid grant (400) |
| --- | --- | ---: | ---: | ---: | ---: |
| PostgreSQL | Authorization code | 2 | 0 | 2 | 0 |
| PostgreSQL | Refresh | 2 | 0 | 1 | 1 |
| SQL Server | Authorization code | 2 | 0 | 2 | 0 |
| SQL Server | Refresh | 2 | 0 | 1 | 1 |

Three unavailable responses per store are availability failures under forced contention. The tests require independent durable evidence. The code was spent, final replay returned `invalid_grant`, the authorization was preserved and no linked credential remained valid. For refresh, the affected family was blocked and its authorization revoked. A subsequent use was rejected. An unrelated family could still rotate and its access worked on both issuers. A transaction may still have committed even when neither request received credentials. The tests allow at most one matching issuance or rotation and verify containment even if publication fails. Do not resubmit a one-use credential after an ambiguous response in operational traffic.

Private population receipt SHA-256 values were `7fc25866ae5a155a4c59aa56267fa40b29a34f54cb75bb3698e2bb77a695dd0b` for PostgreSQL and `34863ddf12d3fae315388edf090ca247074ba172678a50410ab12ec677bce52e` for SQL Server.
