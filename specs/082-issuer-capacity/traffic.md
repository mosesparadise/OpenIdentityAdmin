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
