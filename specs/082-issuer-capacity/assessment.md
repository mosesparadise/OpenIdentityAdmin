# T019 · Reference workload assessment

[Approved NFRs](../../docs/approved-v0.2/00-prd.md) · [Run protocol](../078-capacity-evidence/quickstart.md) · [Native results](traffic.md) · [Verification](verification.md)

**Keep R1 internal.** Neither provider has demonstrated the reference service levels. The new admission and retention limits allow a balanced first run on paper. The time spent on accounting alone makes the shared governance lock the first performance concern.

## NFR-02/03 · What the two runs represent

Both PostgreSQL 18.6 and SQL Server 2022 (16.0.4295) started at 42 Platform migrations. Each population lease verified 100,000 disabled users, 5,000 disabled device applications, 10,000 expired and revoked access tokens and 990,000 audit intents before live controls. This covers the historical counts. The starting mix contains no machine history. [Final-slot tests](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/ManagedApplications/ManagedCacheHistoryTests.cs) exercise a full machine pool separately.

The engines ran sequentially on one Linux worker with a 4-vCPU quota and 16 GiB memory limit. The database, driver and paired in-process HTTPS hosts shared resources. The tests used .NET 10.0.16 Debug, local trust and unpooled connections. This cannot establish independent resource budgets or behavior through redundant ingress.

For **each** engine still require two separate 2-vCPU/4-GB Release instances, a separate 4-vCPU/16-GB database and an independent driver. Bind the [topology declaration](../../scripts/capacity/topology.py) to the reviewed package and independently verify effective placement, software, limits and live population. Record storage, network, isolation, pooling, authentication, key sizes, algorithms, token lifetimes and competing work.

## NFR-04 · Admission, errors and latency

For a warm 1,800-second run, schedule both streams concurrently. Measure from scheduled arrival through completion. Report service latency separately. Each stream must independently have p95 **below 500 ms** and unexpected errors **below 0.1%** on each provider.

| Stream | Offers per second | Offers | Most errors allowed | Least successes required |
| --- | ---: | ---: | ---: | ---: |
| Authenticated catalogue via browser backend and Admin API | 20 | 36,000 | 35 | 35,965 |
| Confidential machine client credentials, no refresh | 50 | 90,000 | 89 | 89,911 |

Count throttling, capacity denials, timeouts, transport errors and invalid success bodies. Missing offers or unverifiable outcomes invalidate the run. Do not average providers, combine warm-up with measurement or treat a security failure as part of the error allowance.

[Preflight](bounds.md) with 10,000 other managed tokens, zero machine tokens and zero managed authorizations models a 300-second warm-up, new windows and no competitors. It budgets 15,000 warm-up machine rows, leaving 95,000. At 50% per peer the measured ceiling is 90,000. At 61% on the first peer the ceiling falls to 89,100, short by 811. Even the balanced case assumes timely settlement. After 105,000 successful exchanges only 5,000 machine slots remain. At 50 per second these last 100 seconds. Recheck [occupancy](../../docs/operations/issuer-capacity.md) before every run.

### Observed mixed traffic

T016 repeated T014 with the same short schedule and full historical profile. Each stream offered one request per second for two warm-up seconds and **two measured seconds**. Each table cell reports scheduled p50 / p95 / p99 in milliseconds for two measured successes. Both streams reached both peers. There were zero errors among these four measured offers per provider per trial.

| Trial and engine | Catalogue | Machine |
| --- | --- | --- |
| T014 PostgreSQL | 359.820 / 409.033 / 409.033 | 459.216 / 503.018 / 503.018 |
| T016 PostgreSQL | 100.026 / 105.520 / 105.520 | 218.268 / 234.080 / 234.080 |
| T014 SQL Server | 146.489 / 193.133 / 193.133 | 296.210 / 339.393 / 339.393 |
| T016 SQL Server | 99.182 / 114.887 / 114.887 | 256.280 / 338.796 / 338.796 |

The PostgreSQL T014 exchange exceeded 500 ms. The repeat does not erase that observation. Neither sample size supports a sustained rate or tail estimate. In separate T016 overload phases each engine recorded two deliberate 429s, one during warm-up and one during measurement. All eight recovery offers succeeded per engine. Each [contended grant trial](traffic.md#contended-one-use-credentials) also produced three HTTP 503 responses across the two grant types per engine. Keep these service failures visible independently of successful containment.

At 50 exchanges per second all work serialized on a single lock must average at most 20 ms per exchange before competing traffic. In the separate T016 population probe, median time for two accounting reads under that lock across five repeats after initialization was 35.804 ms on PostgreSQL and 62.752 ms on SQL Server. All ten repeat pairs exceeded 20 ms, consistent with [two earlier series](measurements.md). These timings exclude credential checks, signing and commit. Measure actual wait and hold distributions under concurrent writes before estimating throughput.

## NFR-05/07 · Enforcement and availability

In the T016 population trial each action was bracketed by authenticated reads on both peers. Intervals in milliseconds run from the committed transaction callback through the mutation response and last required online decision. A callback can trail actual commit.

| Engine | Token revoked | Application disabled | Directory permission removed |
| --- | ---: | ---: | ---: |
| PostgreSQL | 214.787 | 201.528 | 156.597 |
| SQL Server | 227.873 | 333.564 | 229.550 |

All six intervals and the [earlier T015 observations](traffic.md#t015--online-withdrawal-with-both-peers-warm) fell within five seconds. Unaffected access continued. Repeat from the actual commit under reference traffic through all applicable platform APIs, including current sessions. Require the expected denials, an unexpired credential and independent positive controls. Document maximum lifetime plus skew for external offline validators.

The recovery phase supplies no monthly availability estimate. Require a [complete UTC month](../078-capacity-evidence/quickstart.md#account-for-monthly-service-availability) per deployment, including maintenance, dependency failures and observation gaps, to assess 99.9%.
