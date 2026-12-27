# M09-C · Paired rehearsal on 27 December 2026

[Reproduce the run](quickstart.md#rehearse-both-engines-and-retain-the-evidence) · [Full population measurements](dataset.md) · [Test history](verification.md)

**The short rehearsal passed on both databases. The 30-minute reference workload remains blocked.** The current issuer limits rule out the required exchange throughput even before accounting for the database or other traffic. Keep the limits in place pending capacity and security review.

## Scope and evidence

The administrator tests ran from `f0e0c73f9a45dd01684dd0732f372148d5608817` with .NET SDK 10.0.405, Debug and runtime 10.0.16. Only the reporting, workflow and documentation changes were in progress. One shared Linux x64 worker with a four-CPU quota and 16 GiB of memory hosted the driver, application peers and disposable database. PostgreSQL 18.6 ran first, then SQL Server 2022 (16.0.4295). Both reported 42 Platform migrations.

All three tests ran on separate fresh leases per engine. The dataset check counted 257 users, 27 applications and policies, 54 revoked tokens and 5,346 audit events. Traffic and replay used that small seed plus their own live fixtures. The earlier 100,000-user population exercise measured storage and component reads separately.

| Provider export | SHA-256 |
| --- | --- |
| [PostgreSQL](results/PostgreSql.json) | `feb7192e25bf7a459fc003fa9783d6c125d594946f492cfa41f09669cff5bcd2` |
| [SQL Server](results/SqlServer.json) | `2e715bbd8df960060a633a8bd0bac4e182e986c88a5fabe87ff380bd6f1c42f4` |

Use the [comparison command](quickstart.md#compare-the-two-short-diagnostics) with this revision and these digests. The original local TRX digests are `7438500abf29e9c382558b68845a86bb63f2bbe3e8c46d8146fbf1feb6240311` for PostgreSQL and `7456a806d17097c0e4576a5ebbe64dc25af765cbae0c76ec9dff682cd4c32207` for SQL Server. These identify private observations. Local provenance is operator-declared.

## Authenticated traffic

Each stream offered one request per second for two seconds of warm-up and two seconds of measurement. Each engine completed all 32 scheduled requests inside their windows, with 16 successful catalogue reads and 14 successful client credentials exchanges. Two primary issuer exchanges were deliberately throttled while its concurrency permits were held. The peer served both of its exchanges. Releasing the permits restored all four exchanges in recovery. Concurrent stages reached two in flight against the driver's ceiling of eight.

Each cell shows scheduled **p50 / p95** in milliseconds including dispatch delay and failures. With only two completions, p95 and p99 both equal the slower observation. Warm-up and measurement are separate. The exports also include service latency, successful request timings and resource deltas.

| Stage and operation | PostgreSQL warm-up | PostgreSQL measured | SQL Server warm-up | SQL Server measured |
| --- | ---: | ---: | ---: | ---: |
| Isolated read | 284.45 / 516.88 | 74.49 / 84.61 | 245.56 / 487.39 | 95.64 / 111.65 |
| Isolated exchange | 198.96 / 257.35 | 215.84 / 370.28 | 261.62 / 342.88 | 212.52 / 227.34 |
| Mixed read | 130.84 / 172.57 | 74.84 / 102.81 | 169.83 / 180.73 | 137.04 / 190.07 |
| Mixed exchange | 223.96 / 269.32 | 191.55 / 236.95 | 316.32 / 339.68 | 214.04 / 295.50 |
| Overload read | 57.71 / 99.56 | 68.41 / 96.39 | 86.79 / 97.90 | 78.32 / 135.23 |
| Overload exchange | 5.58 / 159.60 | 6.74 / 158.94 | 6.56 / 202.62 | 8.09 / 214.14 |
| Recovery read | 67.14 / 100.35 | 72.95 / 89.54 | 71.67 / 96.55 | 73.26 / 107.77 |
| Recovery exchange | 163.98 / 167.31 | 150.12 / 174.17 | 162.09 / 218.14 | 174.10 / 188.91 |

The first PostgreSQL read phase exceeded 500 ms during warm-up. The low exchange p50 during overload includes the fast rejection. Successful exchange throughput there fell to 0.5/s on each engine. Every other stream achieved 1/s. No measured short phase can establish performance at 20 reads and 50 exchanges per second.

The mixed stage used 3.50 process CPU seconds over 4.01 seconds on PostgreSQL and 4.28 over 4.00 seconds on SQL Server, including the driver and application hosts. PostgreSQL reported 23,646 block hits, zero block reads and no deadlocks. SQL Server reported 106,496 file bytes written and 18 ms of write stalls. These counters have different scopes. Neither sample establishes saturation or provider superiority.

## Authority and contention

Elapsed milliseconds run from the corresponding commit until both peers enforced the change with the unaffected control still working. All 36 concurrent reads completed on each engine across these checks.

| Engine | Token revoked | Application disabled | Permission removed |
| --- | ---: | ---: | ---: |
| PostgreSQL | 240.92 | 216.97 | 147.16 |
| SQL Server | 376.51 | 311.57 | 161.07 |

Both engines enforced the tested changes within five seconds under light traffic. Offline verifier behavior and other endpoints require separate evidence.

Each engine completed 24 more reads during deliberately contended code and refresh races. Neither race published credentials. The two code requests returned 503. The refresh competitors returned one 503 and one `invalid_grant`. Subsequent replay failed, the affected refresh family was blocked and the unrelated family renewed. Count all three 503s per engine as availability failures in these separate races. The safety checks do not excuse them.

## Remaining decisions

1. **Admission.** Two fixed windows of 600 permits per minute, one per issuer, can admit at most 37,200 protected requests across 31 intersected windows. Even with every permit dedicated to exchanges, the error limit requires 89,911 successes from 90,000 offers. Review a capacity design that meets demand while preserving abuse protections. A target change requires explicit approval.
2. **Retained state.** The 10,000 managed historical tokens leave 10,000 slots under the 20,000-row cap before live fixtures and warm-up. Without reclamation this permits at most 200 seconds of successful issuance at 50/s. Review safe retention, revocation and audit requirements together. Keep the existing records and controls intact.
3. **Acceptance.** After both constraints are addressed, repeat preflight and run each engine on the specified isolated Release topology with the full population. Include all 36,000 reads, 90,000 exchanges, errors, authority checks and resource observations. NFR-03/04/05 remain open. For NFR-07 collect a complete UTC month of service observations and deployment evidence. No monthly availability result is available.
