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

[Machine issuance](../../src/backend/IdentityPlatform.AuthServer/Features/Protocol/ManagedApplications/MachineIssuance.cs) now uses a separate [110,000-row pool](../082-issuer-capacity/bounds.md) for exact machine access tokens, shared across issuers. The 20,000-token pool still covers interactive, device and other managed rows. Count both pools even for expired, revoked, disabled and retired history. More clients cannot expand either budget.

Keep these controls intact. Report constraints before authorizing a long run. Do not restart nodes, purge state, remove checks or exclude denials to obtain a passing number. Any proposed change to security limits or the target needs separate review.

## Review admission and storage before running

Run the [offline check](../../scripts/capacity/preflight.py) from the candidate checkout. Supply the machine access subset within the total managed token count. Use observed managed token and authorization counts across all application policies **before warm-up**, including expired and revoked entries. Recheck these counts after warm-up and after drain. An empty store gives the most optimistic example.

```sh
python3 scripts/test_capacity_preflight.py
python3 -m scripts.capacity.preflight --managed-tokens 0 --machine-tokens 0 --managed-authorizations 0
```

Choose 1–300 whole seconds with `--warmup-seconds`. The default reserves five minutes of traffic, or 15,000 native token writes before measurement. Do not include these planned writes in the starting counts. With no competing work, 5,000 existing machine rows leave room for all 90,000 measured exchanges. At 5,089 existing rows there is room for exactly the required 89,911 successes.

Specify two counts in issuer order for each competing workload. The default assumes zero on both peers. Reserve other uncredited attempts with `--competing-attempts` and other published machine grants with `--competing-machines`. If some uncredited attempts also commit machine tokens, specify this subset with `--committed-attempts`. Never count these again as published grants. Review the [budget assumptions](../082-issuer-capacity/bounds.md#t010--planning-the-reference-run) before use.

```sh
python3 -m scripts.capacity.preflight --managed-tokens 10000 --machine-tokens 0 --managed-authorizations 0 \
  --warmup-seconds 300 --competing-attempts 120 40 --competing-machines 80 60
```

For a [routing check](../082-issuer-capacity/bounds.md#t011--when-each-arrival-fits), use `--first-peer-percent 61` to spread 61% of the exchanges across the first issuer. The default is 50%. Set each admission window's age at warm-up start with `--window-age-ms 58960 0`. Ages range from 0 through 59,999 milliseconds and default to zero. Supply the measured ages when known and compare plausible alternatives before relying on the budget. Review `scheduled_denials`, each issuer's count and `scheduled_success_upper_bound`. The latter accounts for storage, per-peer routing and the timing of every arrival.

A blocked model exits 1, invalid inputs or unreviewed source drift exit 2 and an inconclusive model requiring measurement exits 0. Review the full listed source set before updating its digest. A matching source digest cannot attest to deployed binaries or configuration.

At most 31 fixed windows can intersect the half-open interval per uninterrupted issuer. At 1,800 protected requests per minute on each of two peers the combined upper bound is 111,600. Each peer also holds at most 600 uncredited requests per minute. Only committed machine exchanges with confirmed server publication can return their own attempt. Other requests, including failures, retain their charge. The former 37,200 total applies to the [original rehearsal](findings.md). The 50/s target requires 89,911 successes. Without reclamation, an empty machine pool allows at most 110,000 successful issuances. Over 20,000 other tokens or over 2,000 managed authorizations closes machine admission. The empty example exits 0 and still requires measurement. Uneven routing, competing traffic, timeouts, concurrency and actual storage costs can reduce throughput. Track work admitted after the measurement interval separately during drain.

## Verify the declaration

Run `python3 -m scripts.capacity.topology worker` to report local Linux cgroup ceilings and process affinity. Missing or unlimited values remain unknown. This observation is always diagnostic. Check [topology controls](../../scripts/test_capacity_topology.py) with `python3 scripts/test_capacity_topology.py`.

Create a private UTF-8 declaration of at most 4,096 bytes using the following shape. Replace the revision and digest placeholders with full lowercase hexadecimal values. Supply the trusted values to the command independently using the [release verification procedure](../077-release-packaging/quickstart.md).

```json
{
  "format": 1,
  "revision": "<40 digits>",
  "digest": "<64 digits>",
  "provider": "PostgreSql",
  "engine": "18.1",
  "runtime": "10.0.16",
  "build": "Release",
  "layout": "dedicated",
  "nodes": {
    "app1":     {"placement": 1, "millicpu": 2000, "memory_bytes": 4294967296},
    "app2":     {"placement": 2, "millicpu": 2000, "memory_bytes": 4294967296},
    "database": {"placement": 3, "millicpu": 4000, "memory_bytes": 17179869184},
    "driver":   {"placement": 4, "millicpu": 2000, "memory_bytes": 2147483648}
  }
}
```

```sh
python3 -m scripts.capacity.topology verify "$declaration" "$package" --revision "$revision" --digest "$digest"
```

Record the actual build for PostgreSQL 18 or SQL Server 2022 (`SqlServer`, engine 16.0.x.y). Use the same positive integer placement for roles sharing a host. For this profile, 1 vCPU is 1,000 millicpu and allocations use binary GiB. Enter effective limits in bytes. The driver must be separate and its size is recorded. Use `shared` when resources are shared. A mismatched allocation or location gives `diagnostic`. Invalid evidence exits 2.

A `declared-match` verifies consistency of the declaration with the supplied release package and reviewed policy sources. Independently substantiate placement, effective runtime and the deployed software before interpreting measurements. This check leaves the admission blocker unchanged.

## Prepare synthetic users

Use the repository SDK, Docker and pinned Aspire providers. The [dataset test](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityDatasetTests.cs) leases a fresh migrated platform database per provider. It uses the restricted runtime identity, takes no external connection input and disposes the lease. Protect the test results as internal evidence. Run the providers sequentially on a private test worker.

```sh
project=tests/aspire/IdentityPlatform.Administrator.Tests
dotnet restore "$project" --locked-mode
dotnet build "$project" --no-restore
for provider in PostgreSql SqlServer
do
  dotnet test --project "$project" --no-build --no-restore --parallel none \
    --filter "FullyQualifiedName~CapacityDatasetTests&Provider=$provider" || exit 1
done
```

Keep `IDENTITY_CAPACITY_DATASET` unset for the small CI profile. Set it to `population` explicitly for the 100,000-user exercise. Provision storage for the full table, indexes and transaction log before using that profile. The small profile loads 257 accounts. Both use the same [user loader](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityUsers.cs). Each account is disabled and has a distinct identifier, username, normalized name and inert stamps. No account can authenticate. The test verifies the complete range after commit, samples Identity lookups at batch boundaries and rejects an occupied range. Loading historical rows directly measures fixture preparation and excludes the ordinary account creation journey.

The same test loads 27 applications on the small profile or 5,000 on the population profile. The [application loader](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityApplications.cs) uses the native OpenIddict manager for public device registrations. Their fixed-width client IDs occupy the native unique index. Separate disabled product policies keep these unretired records visible in the catalogue. They have no assigned scopes, credentials, callback URLs or system bindings. The test first occupies the last small client ID, checks atomic rollback and removes that single test registration. After loading, it compares all native rows with their policies, traverses the catalogue in order and checks details at both ends. Use separate clients for live protocol traffic.

## Prepare token and audit history

The dataset test also runs the [token loader](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityHistory.cs) and [journal generator](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityJournal.cs). Keep delivery workers and receivers disconnected. Every event is a pending synthetic platform journal entry. No forwarding, receipt or external audit result is implied.

| Profile | Revoked tokens | Audit events | Combined history |
| --- | ---: | ---: | ---: |
| Small | 54 | 5,346 | 5,400 |
| Population | 10,000 | 990,000 | 1,000,000 |

Each historical application owns two expired, revoked access-token rows and is the target of 198 application edit events. Tokens refer to distinct disabled users and carry no authorization, payload, reference ID or properties. Audit actors cycle through the user population. Events share timestamp buckets of 32. The fixture rolls back a two-table probe and rejects occupied stores. It commits the tokens and first audit batch together, then commits at most 25,000 events per statement to bound log growth. On any failure discard the entire lease. Do not resume a partial import.

The 10,000 revoked device rows occupy half of the non-machine pool. Recheck actual occupancy before and after traffic, including any additional grants and warm-up. The preflight for this fresh population uses `--managed-tokens 10000 --machine-tokens 0 --managed-authorizations 0`.

## Inspect dataset evidence

Run the dataset commands above with `--report-trx` and a separate private `--results-directory` per provider and profile. Require one passing test and one `CAPACITY_DATASET` line in that result. The [observer](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityEvidence.cs) reports server version, applied Platform migration count, measured row and byte counts, three single read durations in milliseconds and corresponding plan counts in this order.

1. First catalogue page with lookahead.
2. Final catalogue page without lookahead.
3. Latest 26 journal rows from a one-day interval ending just after the fixture timestamp. This direct EF query tests the journal ordering within a timestamp tie and excludes the audit API projection.

The runtime role executes each query once on an open connection, with interception and materialization included. The [interceptor](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityCommand.cs) copies only those three native selects and their typed parameters for separate execution on a dedicated fixture administrator connection. PostgreSQL uses EXPLAIN ANALYZE with buffers. SQL Server uses STATISTICS XML. The [plan summary](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityPlan.cs) requires actual root row counts and retains operator counts by native label only. No execution plan, SQL text, parameters or connection strings belong in the report. See the [diagnostic results](dataset.md) for interpretation.

The same dataset line now includes [issuer accounting measurements](../082-issuer-capacity/measurements.md) in `budget`. Inspect `Expected`, the six entries in `Samples` and the separate `Resources` interval. Divide `LockTicks`, `FirstTicks`, `SecondTicks` and `CleanupTicks` by 10,000 for milliseconds. Keep the first observation separate. Require five reader advances per check. The [paired receipt checker](../../scripts/capacity/rehearse.py) validates this series on the declared profile. Keep the opt-in population result separate from CI receipts.

In `budget.Plans`, check roles 0, 1 and 2 for the authorization total, token totals and remaining non-access metadata respectively. Expect one row, one row and zero rows on the two historical profiles. This separate [replay](../082-issuer-capacity/measurements.md#t013--work-behind-each-result) runs after all timed samples and outside the lock. Compare the operator summaries within each engine.

## Generate the arrival schedule

The [shared schedule](../../tests/shared/Capacity/CapacitySchedule.cs) uses a single monotonic origin and two adjacent half-open windows. Warm-up occupies the first 0 to 300 whole seconds. A reference schedule requires positive warm-up, 1,800 measurement seconds and the specified 20 and 50 offers per second. A shorter window, disabled stream or different rate is diagnostic. Each stream is bounded at 100 offers per second in the test harness.

Compute each offset directly from the ordinal divided by the stream rate, rounded down to a 100 ns tick. Both streams start at zero in each phase. Alternate nodes by per-stream ordinal within that phase, regardless of the fate of earlier offers. Both offers survive simultaneous deadlines. Wait against absolute offsets and preserve original due times when a timer wakes late. Admission must be nonblocking. Preserve the phase label even for responses that cross the boundary.

Run the [virtual-time controls](../../tests/backend/IdentityPlatform.Host.Tests/Features/Capacity/CapacityScheduleTests.cs) without real traffic.

```sh
dotnet test --project tests/backend/IdentityPlatform.Host.Tests --filter 'FullyQualifiedName~Features.Capacity.'
```

## Bound dispatch and account for every offer

Use one [driver](../../tests/shared/Capacity/CapacityDriver.cs) per run. Choose a shared limit of 1 to 256 reserved operations and an operation timeout from 1 ms to one minute. Record both. The limit includes dispatched work that has yet to start. Admission never queues behind a full slot. Each offer expires at the next same-stream deadline or the end of its phase. Recheck on the worker before calling the handler once. A handler must perform at most one operation and must honor cancellation. It may report a validated success, a denial, throttling, a transport error, malformed evidence or a security failure. The driver catches synchronous and asynchronous faults without exporting their content.

Keep busy and late offers, cancellations and unfinished operations in the denominator. A late success at or beyond the operation timeout counts as a timeout. A security failure remains visible even on a late return. Keep a reserved slot until the underlying handler exits. Finish the drain within the operation timeout plus one second from the planned end or earlier stop. Discard a cancelled or undrained run. Preserve the frozen observations, retain ownership of outstanding tasks through `Cleanup` and isolate the fixture until they exit. Never reuse the driver or start a replacement operation for a missed offer.

The [driver controls](../../tests/backend/IdentityPlatform.Host.Tests/Features/Capacity/CapacityDriverTests.cs) run under the same Host filter as the schedule.

## Interpret each stream

The [report](../../tests/shared/Capacity/CapacityReport.cs) compares every sample with the original ordered schedule and validates outcome and timestamp combinations. Keep separate rows by phase, stream and provider. Successful throughput is successful completions before the original window closes divided by the scheduled seconds. The count of all successful offers includes any later completions during drain. Subtract in-window counts from totals to identify late completions. Never move a warm-up request into the measurement population.

Latency uses 100 ns ticks. Sort completed observations, select the ceiling of the requested percentile times the sample count and use that one-based rank. Scheduled latency includes dispatch delay. Service latency starts at actual invocation. Both include completed failures. Successful scheduled latency is an additional diagnostic. No completion means no percentile. Each non-success counts as an error, even when it has no timing. Grade with integer arithmetic before display rounding.

The numerical flag requires a reference schedule, successful drain, no cancellation or security failure across either phase, and both measured streams strictly below the scheduled p95 and error limits. It does not attest to hardware, route authentication, warm-up readiness, state transitions or operational acceptance. The [boundary tests](../../tests/backend/IdentityPlatform.Host.Tests/Features/Capacity/CapacityReportTests.cs) run with the same Host filter.

## Read bounded resource observations

The [observer](../../tests/shared/Capacity/CapacityResources.cs) takes two snapshots around a workload. It reports runtime version, visible processor count, elapsed and probe overhead in 100 ns ticks, process CPU ticks, allocated bytes, collection counts and initial and final working set in bytes. Process counters include the driver and any in-process hosts. CPU can accumulate faster than wall time on multiple cores. Endpoints are sampled gauges and cannot establish peak memory. When observing a driver run, include warm-up and bounded drain. The dataset test observes just the three read probes, excluding plan replay.

A [separate observer](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityStorageProbe.cs) on the disposable Platform database reads aggregate counters before and after the process interval. Commands have a three-second command timeout and a five-second cancellation budget each. They include no request or session text. PostgreSQL reports blocks read, block hits, temporary bytes and deadlocks. SQL Server reports file bytes read and written and read and write stalls in milliseconds. Each database includes background activity and the observer itself. Provider statistics can lag. Zero is a valid delta. A changed reset epoch, counter regression or unavailable probe yields missing evidence. These observations alone cannot establish host or database saturation.

Keep only the resource report alongside validated workload aggregates. Exclude raw counters, host and database identifiers, exception details, operation results, credentials and cleanup tasks. The [resource controls](../../tests/backend/IdentityPlatform.Host.Tests/Features/Capacity/CapacityResourceTests.cs) verify units, reset handling, probe placement and output bounds.

## Exercise authenticated reads

Run the [traffic test](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityTrafficTests.cs) using the dataset commands with the filter changed to `FullyQualifiedName~CapacityTrafficTests&Provider=$provider`. Use a trusted development certificate covering the loopback IP and localhost. Keep the test artifacts private. Read only the aggregate lines from a passing result.

Use the small historical population by default. Set `IDENTITY_CAPACITY_DATASET=population` for the [retained-state exercise](../082-issuer-capacity/traffic.md). The fixture prepares the selected profile before real administrator bootstrap, enrollment and audited client registration. These ceremonies add live rows. Two in-process HTTPS browser backends share the session store and protection keys and each uses its own independently hosted API against the same Platform database. Login uses password, unused MFA and native authorization code exchange on the primary route. The test shares the browser cookie jar across loopback ports. Both backends reject requests from fresh anonymous cookie jars before the read probe. Redirects are disabled. The [reader](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityCatalogue.cs) sends no explicit bearer and checks no-store, JSON shape, live authority expiry, exact registered IDs and the lookahead flag. Filtering by the synthetic prefix excludes live registrations.

`CAPACITY_READS` covers two seconds of warm-up followed by two measured seconds at one request per second, alternating peers under an eight-slot driver cap and ten-second operation timeout. Each phase reaches both peers. The read stage must complete without any token exchange. This short path exercises real session validation with advancing time. The shared process, low rate and short duration preclude reference acceptance.

After all traffic, require one `CAPACITY_RETAINED` record. Compare its users, applications, policies, revoked tokens and historical events with the selected profile. Each original token must retain its application and subject. The grouped journal checks cover rows through the fixture timestamp. The paired CI extractor requires the small scale. Keep the population result and its original test report separate.

## Exercise native machine exchanges

The same traffic fixture uses its protected administrator session to provision a confidential service through the BFF. The fixture's management setup reads the server ticket for direct API catalogue writes. That credential stays out of the timed browser and machine clients. The administrator assigns scopes through a versioned management request. The [machine probe](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityMachine.cs) tests denial of an incorrect synthetic secret, fetches trusted discovery keys once and alternates two cookie-free HTTPS clients between two issuer hosts. Both share one canonical issuer, database and signing material. Requests use HTTP Basic client authentication with only `orders.read`. No refresh is requested.

`CAPACITY_EXCHANGE` uses the same short independent warm-up and measurement schedule as the catalogue probe. The timed path includes reading a bounded, non-cacheable three-field response and validating the signed access token. It checks RS256, issuer, type, expiration, audience, exact scope, application-only subject, client, private presenter, absence of email and name claims and uniqueness of the native token ID. After drain the test checks request counts on both hosts, status, timestamps, missing authorization and payload, original scope and audience markers, application revision and issuance audit totals. No tokens, client secrets or response documents are exported.

## Exercise simultaneous requests and recovery

After the individual probes, retain the hosts, session, client and persisted rows. The traffic test runs three stages at one read and one exchange per second with the same two-second warm-up and two-second measurement. The diagnostic driver can admit all eight offers even when earlier responses are outstanding. Each stage checks actual overlap, four reads, two attempted exchanges per issuer, complete drain and cumulative issuance and audit counts.

- `CAPACITY_MIXED` requires successful reads and exchanges.
- `CAPACITY_OVERLOAD` reserves the primary issuer's 16 permits through its configured global limiter on the token partition. Only its exchanges must return the fixed no-store 429 with no redirect or cookie. Each refusal remains an error in the report. An admission miss on the driver cannot satisfy this check. The other issuer and both browser routes must remain usable.
- `CAPACITY_RECOVERY` repeats the schedule immediately after releasing the permits. Require all successes without restarting hosts, replacing credentials or clearing counters.

This deliberately saturates the actual concurrency guard. It cannot identify the traffic rate at which the system saturates naturally. The limiter's fixed-window budget still applies, including the probe reservation.

## Measure online withdrawal during reads

The same traffic case registers a second machine for the same resource and provisions introspection through the normal initializer. Obtain one target token from each issuer and a third token from the original client. Warm both issuers by checking all three. Revoke the first token through the protocol, then disable the target through the management route. Each action runs during its own twelve-second schedule of authenticated catalogue reads at one per second. Require a successful read on each peer before the action and another started on each after the checks, complete drain and no failed reads.

A test-only transaction observer records the monotonic timestamp of the commit carrying the corresponding application audit. Each interval includes the remaining mutation response and concurrent introspections of all three tokens on both issuers. Require the first token inactive, the sibling active until disablement and the control active throughout. All six responses must match within five seconds of each commit with more than five seconds of signed lifetime remaining. Include a new exchange on each issuer for the disabled client in that same interval. Both must return 401 with `invalid_client` and no credentials. After each drain, repeat the introspections. After disablement, verify a fresh control exchange on each issuer by introspection on its peer. Confirm the revoked native ID, retained sibling row, active control, policy state and audit counts from a fresh database scope. See the [population observations](../082-issuer-capacity/traffic.md).

`CAPACITY_WITHDRAWAL` contains elapsed 100 ns ticks and the background read count. This measures online enforcement in a shared test process. Offline signature validation has its own expiry and skew limits.

## Withdraw a directory permission under traffic

Use separate operator and Auditor cookie jars. Sign in the otherwise independent Auditor with a password and authenticator. Warm both browser backend and API pairs by reading the same synthetic directory row as each user. Keep reading applications as the Auditor while the operator submits one reviewed removal of the Auditor role's `users.read` permission through the issuer with fresh MFA.

Measure from the matching grant removal commit through both exact no-store 403 responses and both successful operator reads. Require all four observations within five seconds. Check the reviewed permission, role, actor, authority revision, audit and persisted grant independently. Repeat the two denials and two successes after drain. Reject ticket or source session replacement, new token exchanges, expiration or any lost catalogue read. `CAPACITY_PERMISSION` contains only elapsed ticks and the number of successful background reads.

## Observe native replay during reads

Run `CapacityReplayTests` alongside the traffic test on each engine. Use an isolated disposable lease with the same dataset profile. After the races require `CAPACITY_REPLAY_RETAINED` to match the traffic and dataset history counts. Enable the development offline profile on both test issuers, perform a reviewed web client registration and explicit offline consent, and retain the normal operator cookie and server-side access checks. This exercise is separate from the machine exchange rate.

Race two requests for one genuine PKCE code. In a second stage race one rotating refresh token from one of two independent approvals. For each race hold the governance row until the provider wait graph shows the primary issuer, second issuer and a catalogue reader waiting behind that exact transaction. The test adds a distinct constant SQL comment to each host's governance update for attribution. Release the lock and join both requests, including on observation failure. Require twelve successful scheduled reads around each race.

- Check spent code state, at most one committed issuance with its exact native access and ID pair, unchanged authorization and no new output on a subsequent `invalid_grant` replay. A live issuance may advance observation and retention. Derive these fields from the audit and native rows before comparing the rest of the interaction.
- Require refresh `invalid_grant`, at most one rotation and one replay audit tied to the original authorization and family. Check unchanged expiry, blocked family, revoked authorization and linked tokens, denial on both UserInfo hosts and the unusability of any published successor. Renew the unrelated family and require its bearer to work on both hosts.
- `CAPACITY_REPLAY` reports read counts, published responses and unavailable responses out of two competitors per race. An empty, non-cacheable 503 is an availability failure. The security verdict requires separate replay responses and durable evidence even if neither competitor receives credentials. Keep these induced races separate from the timed service sample.

## Account for monthly service availability

Use one completed UTC calendar month of **service-level** monitoring per deployment. Observe the normal user-facing route through the redundant ingress, issuer and database dependencies. Establish the probe frequency, success predicate and coverage rules in advance. Reconcile overlapping sources into one timeline at the monitor. A failed instance can coexist with working service. Record dependency incidents separately. Never infer coverage from liveness, readiness, one node, a short workload or elapsed time between sparse samples. Include maintenance downtime. Mark unobserved periods unknown.

Export a single regular UTF-8 JSON file. Each interval includes its start and excludes its end, in Unix milliseconds. Use only `up`, `down` or `unknown`. Coalesce adjacent identical states as needed within 50,000 intervals and 4 MiB. Reject overlaps, unsorted, empty or out-of-month spans and extra fields. This synthetic April example has a one-second unobserved gap before the final healthy period.

```json
{"format":1,"deployment":7,"month":"2024-04","intervals":[
  {"start_ms":1711929600000,"end_ms":1711929601000,"state":"down"},
  {"start_ms":1711929602000,"end_ms":1714521600000,"state":"up"}
]}
```

Use the expected positive numeric deployment reference, month and exact export SHA-256 from a separately trusted monitoring record. Keep that provenance and raw observations private. A matching digest checks file identity only.

```sh
python3 scripts/test_capacity_availability.py
python3 -m scripts.capacity.availability "$EXPORT" --month 2024-04 --deployment 7 --sha256 "$MONITOR_DIGEST"
```

The [evaluator](../../scripts/capacity/availability.py) reports known uptime, downtime, unobserved time, longest gap and remaining downtime budget in milliseconds. Availability bounds in parts per million round down for display. Use the full month for the exact 99.9% calculation. The 28, 29, 30 and 31-day budgets are 2,419.2, 2,505.6, 2,592 and 2,678.4 seconds. Equality meets the target only with complete coverage.

Exit 0 means within budget. Exit 1 means known excess downtime or incomplete coverage. Known excess takes precedence over missing observations. Exit 2 means invalid or unverified input. Preserve raw failures for incident review and investigate gaps before claiming compliance. NFR-07 also requires measured service, suitable database service and redundant deployment evidence.

## Compare the two short diagnostics

Use the [paired comparator](../../scripts/capacity/compare.py) with two separately retained exports from the same source revision and runtime. Each must come from the passing traffic and replay cases on its own engine. The private test records and trusted job identity remain the authority for execution, provider version, dataset, configuration and placement.

Use UTF-8 JSON of at most 64 KiB per provider. Use the rehearsal extractor below to generate format 2. It binds `revision` to the declared 40-character lowercase commit hash, `provider` to `PostgreSql` or `SqlServer` and `dataset` to the five checked population counts. Both exports must have the same format and population. Existing format 1 pairs remain readable without population information. The remaining field is `stages`. Use the eight marker names without the `CAPACITY_` prefix as its keys and the unchanged JSON objects emitted after each marker as values. Include READS, EXCHANGE, MIXED, OVERLOAD, RECOVERY, WITHDRAWAL, PERMISSION and REPLAY exactly once. Never include request text, raw test logs or credentials. Record the export digests independently with the run provenance.

```sh
python3 scripts/test_capacity_compare.py
python3 -m scripts.capacity.compare --revision "$REVISION" \
  --postgres "$PG_EXPORT" --postgres-sha256 "$PG_DIGEST" \
  --sql-server "$SQL_EXPORT" --sql-server-sha256 "$SQL_DIGEST"
```

Exit 2 rejects mismatched, incomplete or malformed observations. Exit 0 means the diagnostic reports are consistent. A valid comparison can show slow responses, work finishing during drain and deliberate service failures. Keep the original exports, including unsuccessful attempts. The comparison checks the short two-offer phases, provider-specific counter shapes, exact expected throttles, concurrent reads and withdrawal bounds. It retains phase 0 warm-up and phase 1 measurement separately, with stream 0 management and stream 1 exchange. Times are 100 ns ticks. The output cannot establish reference load, deployment provenance or monthly availability.

## Rehearse both engines and retain the evidence

Use a clean checkout and the private worker configured for the dataset exercise, including trusted loopback HTTPS. Build the administrator tests with the pinned SDK. Run the small dataset, authenticated traffic and replay cases together on each engine. Keep the three leases separate and store the original results outside the checkout.

```sh
set -eu
umask 077
unset IDENTITY_CAPACITY_DATASET
project=tests/aspire/IdentityPlatform.Administrator.Tests
revision=$(git rev-parse HEAD)
evidence=$(mktemp -d)
dotnet restore "$project" --locked-mode
dotnet build "$project" --no-restore
for provider in PostgreSql SqlServer
do
  dotnet test --project "$project" --no-build --no-restore --parallel none \
    --filter "(FullyQualifiedName~CapacityDatasetTests|FullyQualifiedName~CapacityTrafficTests|FullyQualifiedName~CapacityReplayTests)&Provider=$provider" \
    --report-trx --report-trx-filename Administrator.trx --results-directory "$evidence/$provider"
done
python3 scripts/test_capacity_rehearsal.py
python3 -m scripts.capacity.rehearse local --revision "$revision" \
  --postgres "$evidence/PostgreSql/Administrator.trx" \
  --sql-server "$evidence/SqlServer/Administrator.trx" --output "$evidence/summary"
```

For the [full population diagnostic](../082-issuer-capacity/traffic.md), repeat the entire procedure with `export IDENTITY_CAPACITY_DATASET=population` in place of the unset command. Add `--population` immediately after `local` in the rehearsal command. Use new private results directories. The paired check requires the selected history on all six leases. The offer schedule remains short. Leave the variable unset for CI.

The [extractor](../../scripts/capacity/rehearse.py) requires a fresh output directory and one complete TRX file per provider, each at most 16 MiB. It checks the expected test names, pass counters and execution identities. Each marker must occur once in the owning test's standard output. Record the receipt and export digests in `comparison.json` with the private run record. Retain the two provider JSON exports to repeat the comparison. A local revision is an operator declaration. A digest alone cannot establish who produced a result.

In full CI each provider runs the entire Bootstrap inventory. After the coverage identity check, the provider job records the original TRX and sanitized export digests alongside its build identity. The coverage job rechecks both files against the same commit, run and attempt after download. Repeat the entire workflow if an attempt must be replaced. Inspect `capacity/` in `foundation-coverage` within seven days. Keep raw test evidence restricted. See the [paired findings](findings.md) for the limits of these results.
