# Audit workload evidence · 19 December 2026

[Tasks](tasks.md) · [How to reproduce](../../docs/operations/audit-workloads.md) · [Raw measurement objects](samples.json) · [Approved PRD](../../docs/approved-v0.2/00-prd.md)

## What this run establishes

Both engines delivered and reconciled 1,283 documents, including 48 interrupted claims. Both returned 500 validated investigation pages on a million-row Platform journal. Competing workers frequently attempted to claim the same rows. During Platform backlog processing, PostgreSQL recorded 997 losing attempts and SQL Server recorded 1,007 for 1,009 successful deliveries each. These were fenced claim losses. No confirmed delivery was counted twice. A useful follow-up is a controlled one-worker comparison before changing concurrency.

### AW01 · Fixture and controls

One Linux x64 Cloud workspace with a four-CPU quota and 16 GiB memory limit shared by the .NET 10.0.405 Debug test process, Docker 28.4.0 and one database at a time. The processor reported AMD EPYC 7763. [ManagedSchemaFixture](../../tests/persistence/IdentityPlatform.Persistence.Tests/Features/ProviderCompatibility/ManagedSchemaFixture.cs) pins PostgreSQL 18 and SQL Server 2022 by image digest. Each used fresh native migrations, provider defaults for connection pooling and indexes, and separate Platform and session contexts. No manual index hints, cache flushes or server tuning. SQL Server ran first. Use the fixture pins to reproduce the versions.

The [test](../../tests/persistence/IdentityPlatform.Persistence.Tests/Features/ProviderCompatibility/AuditWorkloadTests.cs) ran under its own nonparallel xUnit collection. It uses a test-only clock, independent private Linux directories and loopback TLS with ephemeral P-256/SHA-256 certificates, explicit peer pins, and SHA-256 document validators. No real identities or destination credentials were used. The [ASVS 5.0.0](../../docs/assurance/asvs-5.0.0.csv) V12.1.3, V12.3.2 and V16.4.2 mappings share the [forwarding drill's limits](../067-audit-forwarding/verification.md). The samples contain only provider and phase labels, counts, resource totals and timings.

### AW02 · Platform investigation

One hundred successful calls per row per engine after one warm-up per client. Each call returned 25 events. The first two pages cross a timestamp tie. The oldest interval covers three seconds. The actor query uses a recurring actor among the live records. The latest page uses one client unless marked concurrent. Percentiles are nearest-rank milliseconds. Rates are validated pages per wall second over the measured group. There were zero unexpected read failures. The four-client run has 25 sequential calls per context.

| Provider | Read | p50 ms | p95 ms | p99 ms | Pages/s |
| --- | --- | ---: | ---: | ---: | ---: |
| PostgreSQL | Latest | 0.959 | 1.604 | 2.448 | 929.0 |
| PostgreSQL | Cursor | 1.165 | 1.825 | 2.627 | 756.2 |
| PostgreSQL | Actor | 1.147 | 1.712 | 2.874 | 772.1 |
| PostgreSQL | Oldest interval | 1.037 | 1.688 | 2.911 | 863.9 |
| PostgreSQL | Latest, four clients | 1.389 | 3.457 | 27.770 | 1,559.7 |
| SQL Server | Latest | 0.978 | 1.238 | 2.031 | 895.7 |
| SQL Server | Cursor | 0.962 | 1.256 | 1.524 | 961.8 |
| SQL Server | Actor | 1.138 | 1.581 | 2.220 | 792.0 |
| SQL Server | Oldest interval | 0.980 | 1.304 | 1.849 | 935.2 |
| SQL Server | Latest, four clients | 1.476 | 3.737 | 22.032 | 1,276.7 |

### AW03 · Delivery and recovery

Two consumers per store run in concurrent rounds. A session round polls both Browser and Ticket. Each phase stops at the exact confirmation target with a fixed cap. Elapsed time sums unpaced rounds and excludes the simulated 60-second lease interval. The retry phase includes a single round per store. Rates describe this burst only.

| Provider | Store and phase | Confirmed | Lost claims | Rounds | ms | Documents/s |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| PostgreSQL | Platform backlog | 1,009 | 997 | 63 | 4,071.4 | 247.8 |
| PostgreSQL | Platform recovery | 16 | 16 | 1 | 45.0 | 355.5 |
| PostgreSQL | Sessions backlog | 226 | 222 | 7 | 702.5 | 321.7 |
| PostgreSQL | Sessions recovery | 32 | 32 | 1 | 70.1 | 456.7 |
| SQL Server | Platform backlog | 1,009 | 1,007 | 63 | 7,448.6 | 135.5 |
| SQL Server | Platform recovery | 16 | 16 | 1 | 79.0 | 202.5 |
| SQL Server | Sessions backlog | 226 | 224 | 8 | 1,336.3 | 169.1 |
| SQL Server | Sessions recovery | 32 | 32 | 1 | 175.1 | 182.8 |

### AW04 · Stable handoffs

Median duration of three complete matching evidence captures and total duration of each paged receiver pass. Client connection establishment is included. Listener startup and shutdown are excluded. On each engine the initial pass required 2,566 HTTP requests with 1,283 writes. After the listener restarted, 1,283 probes matched with zero writes. The shared event IDs used across journals produced separate files.

| Provider | Journal | Files | Sweep ms | Publish ms | Reconcile ms |
| --- | --- | ---: | ---: | ---: | ---: |
| PostgreSQL | Platform | 1,025 | 37.3 | 1,035.4 | 351.4 |
| PostgreSQL | Browser | 129 | 4.7 | 89.7 | 43.4 |
| PostgreSQL | Ticket | 129 | 7.0 | 88.8 | 37.9 |
| SQL Server | Platform | 1,025 | 50.1 | 1,089.7 | 504.5 |
| SQL Server | Browser | 129 | 14.1 | 133.2 | 68.8 |
| SQL Server | Ticket | 129 | 10.6 | 146.5 | 79.2 |

### AW05 · Resource scope and limits

| Provider | Measured wall s | Of which bulk history and count s | Test process CPU s | Managed MiB allocated |
| --- | ---: | ---: | ---: | ---: |
| PostgreSQL | 50.362 | 42.263 | 14.688 | 600.1 |
| SQL Server | 53.161 | 38.731 | 23.042 | 731.9 |

The two-provider test command took 2m 30s including startup, migrations and teardown. The history generator introduced 998,975 more Platform records referencing 100,000 synthetic actor IDs and 5,000 application IDs after the file drill. No matching user, application or token rows were created. Only the investigation queries ran against one million rows. There was no concurrent history writer or remote network. Neither the short read bursts nor the individual p99 observations support provider ranking or sustained capacity estimates.

NFR-03/04 acceptance remains with M09-C. It needs the published reference population and two 2-vCPU/4-GB instances with a separate 4-vCPU/16-GB database on each engine. Run warmed end-to-end management reads at 20/s and token exchanges at 50/s for 30 minutes, with p95 under 500 ms and unexpected errors below 0.1%. Collect database CPU, memory, plans and lock waits, network latency, the real cryptographic configuration, and revocation under load. No production forwarding, retention approval, deletion or release assurance follows from this exercise.

## Review and repeatability

Architecture and test review identified potential cross-talk with other queue meter listeners. The workload now runs in a collection with parallel test execution disabled and cleans incomplete temporary directory initialization. Test review added independent checks of the requested historical bounds and native row order and extended interrupted delivery to both session journals. Performance review separated all warm-ups from measured group wall time and stopped each phase at the confirmation target to exclude idle polls. All three reviewers accepted these changes by inspection.

Run the [two profile commands](../../docs/operations/audit-workloads.md). The larger profile passed both cases without skips. The raw objects are the JSON values from the two passing TRX outputs with whitespace normalized. All 112 numeric cells in the tables were checked against those values. The measurements are conditional on all assertions in `Given_SyntheticHistory_When_WorkersCompete_Then_AllJournalsRecoverAndReconcile`.

The persistence selection now requires 54 cases per provider. Exact native discovery matched 108 cases. The initial selection suite caught stale expected totals in the AppHost, issuer and lifecycle checks. After aligning the counts, 257 tests across 17 selection, coverage, evidence and mutation tooling suites passed. No browser flow, endpoint, authorization policy, service activation or schema changed.

The first local full build under concurrent database testing hit the analysis script's five-minute limit. The next build completed and the code-quality gate identified unnamed fixture values and an oversized scenario. After extracting profile selection and naming the SQL templates, counts and labels, `python3 scripts/check-static-analysis.py --self-test` passed the solution build, formatting, code-quality rules and seeded controls. No allowances or timeouts changed. The solution restore used `--locked-mode`. All five architecture cases passed.

An early incremental build still used the original 257-row small corpus. A forced rebuild confirmed 4,096 rows on each engine, including the historical generator. The two workload cases ran alongside four delivery cases with ordinary xUnit scheduling. Ten additional forwarding, integrity, evidence and retention cases passed with serial scheduling. After the final code-quality changes the two workload profiles ran again with serial scheduling. Each provider returned the expected dataset size and all sampled calls passed. The tables use the final larger run only. The raw TRX files remain outside the repository.

## Browser verification follow-up

The first [PostgreSQL WebKit Accounts job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50517812216/job/155876638160) timed out at the Manage link after external sign-in and failed a focus assertion after canceling a recovery request. The original tests passed locally on PostgreSQL with WebKit 26.6. The sanitized hosted logs do not establish the underlying cause.

The revised test observes the sign-in POST response and requires the redirect and the account home URL before continuing. The Users journey checks the filtered directory GET and waits for the replacement row before asserting focus after recovery, unlock and disable cancellation. It never moves focus on behalf of the application. Test review confirmed the assertions and deadlines remain in place. These changes affect only the browser harness.

The revised FederationBrowserTests and UserDirectoryBrowserTests passed together on PostgreSQL with headless WebKit 26.6, with zero skips. The local Linux setup used the existing WPE browser bundle and a synthetic public trust bundle. After a launch failure, the local run bypassed Playwright's graphical host library check for the headless engine. TLS validation stayed enabled. Hosted provisioning is unchanged.
