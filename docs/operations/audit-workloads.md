# Reproduce the audit workload

This drill measures Platform investigation reads and durable audit handling on real PostgreSQL and SQL Server. Use it to investigate regressions under controlled conditions. The [measured results](../../specs/068-audit-workloads/verification.md) apply only to the recorded topology.

## Run both providers

Use a Linux host with Docker, the pinned .NET SDK and permission to start disposable databases and a loopback HTTPS listener. Allow free space for the engine images, database files and transaction logs. Use an otherwise idle machine. No database URL, signing secret, existing spool or external collector is needed. The harness creates its own databases, temporary private directories and one-use trust root.

From the repository root, run the following commands. Use an empty results directory for each invocation.

```sh
project=tests/persistence/IdentityPlatform.Persistence.Tests
dotnet restore "$project" --locked-mode
dotnet build "$project" --no-restore
dotnet test --project "$project" --no-build --no-restore --parallel none \
  --filter 'FullyQualifiedName~AuditWorkloadTests' --report-trx \
  --results-directory "$PWD/artifacts/audit-small"

IDENTITY_AUDIT_WORKLOAD=million dotnet test --project "$project" \
  --no-build --no-restore --parallel none \
  --filter 'FullyQualifiedName~AuditWorkloadTests' --report-trx \
  --results-directory "$PWD/artifacts/audit-million"
```

Leave `IDENTITY_AUDIT_WORKLOAD` unset for the first command and CI. Only the explicit value `million` requests a larger run. The existing three-minute deadline per fixture includes startup and migrations. Treat any timeout, failed check or missing provider as an incomplete run. Preserve diagnostic results privately and investigate before comparing timings.

| Input per provider | CI | Larger run |
| --- | ---: | ---: |
| Live Platform events | 257 | 1,025 |
| Browser events | 33 | 129 |
| Ticket events | 33 | 129 |
| Total delivered documents | 323 | 1,283 |
| Platform rows after adding history | 4,096 | 1,000,000 |
| Measured reads per shape | 12 | 100 |

## What runs

1. Migrate both stores in one disposable provider instance. Generate matching keys across journals, 32 events per timestamp bucket and a frequent actor on every fourth live Platform record. Identifiers and TLS credentials are freshly generated. The clock governing audit events and claims is synthetic.
2. Leave 16 active leases in each journal. Run two independent Platform workers, then two session workers covering Browser and Ticket. Poll immediately with no hosted idle delays. Confirm every other event during the final protected second. Advance one second to expiry and recover the interrupted batches. Count losing claim attempts separately. A read failure, unexpected retry, unconfirmed write or wrong receipt count fails the run.
3. Freeze writes. Capture each full evidence digest three times and require the same result and exact count. Publish pages of up to 128 verified files to a mutually authenticated receiver on IPv4 loopback. Restart the listener with the same disk contents and reconcile every page. Require one HEAD and one PUT per file initially, then one HEAD and zero writes per file. No production service is activated.
4. Extend Platform history in batches of up to 25,000, using native series generation and the migrated indexes. The added rows reference synthetic actor and application identifiers. No accounts, clients or tokens are provisioned. These rows have no delivery measurements. Each group warms its own contexts. Read 25 records per call using the API reader directly. Check newest, second page across equal timestamps, frequent actor and the oldest three-second interval. Repeat newest with four independent contexts.
5. Require two successful results and no skips. Each TRX test output contains a single `AUDIT_WORKLOAD ` line followed by JSON. Retain only the measurement objects for comparisons. Raw TRX files can include local paths and diagnostics. Never copy them into public evidence.

## Interpret the numbers

Use nearest ranks on sorted milliseconds, rounding the rank up. Use the group wall time for throughput, including result validation and excluding context setup and warm-up. Individual read latencies exclude validation. Concurrent clients run closed-loop without pacing. Divide confirmed documents by summed poll seconds for a drain rate. Session polls include both journals. Initial delivery and receiver passes include first-use costs. Sweep samples include all pages. Compare the same dataset and operating conditions and repeat on a dedicated host before attributing differences to a provider.

The resource fields describe the test process from seeding through the final reads. CPU time is summed across its threads. Managed allocations are cumulative bytes, independent of retained heap size. Database resource usage, process startup, migrations, scheduled worker delays, account authorization, HTTP management calls and token exchanges are outside those figures. Use the [PRD reference run](../approved-v0.2/00-prd.md) for production sizing.
