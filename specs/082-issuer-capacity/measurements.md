# Retained-state measurements

[Scope and limits](bounds.md) · [History](verification.md) · [Reproduction](../078-capacity-evidence/quickstart.md#inspect-dataset-evidence)

## T012 · Accounting with historical device records

The [issuer probe](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityBudget.cs) runs after synthetic dataset verification and catalogue reads. Each sample opens a fresh runtime scope and transaction, takes the ordinary governance lock, calls the production [accounting query](../../src/persistence/IdentityPlatform.Infrastructure/Features/Identity/ManagedApplications/ManagedNativeBudget.cs) twice and rolls back. Both calls must see the same occupancy. The lock revision must remain unchanged after all six samples. The first observation includes initialization costs and is listed separately. The five repeats use fresh connections. No manual cache flushes or statistics changes.

The small profile uses 257 users, 27 applications, 54 revoked access tokens and 5,346 historical audit intents. The population profile uses 100,000 users, 5,000 applications, 10,000 revoked access tokens and 990,000 historical intents. Both profiles use expired tokens on disabled device applications. There are no machine tokens, authorizations or cached requests. The test requires five reader advances per call on either profile, including three end probes. That limit constrains data transfer, while database work can grow with history.

Each profile ran PostgreSQL 18.6 then SQL Server 16.0.4295 on disposable databases with 42 Platform migrations. The driver and database shared one Linux x64 worker with four CPUs and 16 GiB, Docker 28.4.0 vfs and .NET 10.0.16 Debug. Connection pooling was disabled. No external client or worker ran.

### Elapsed milliseconds

Lock time includes sending and completing the uncontended acquisition commands. The next two columns time each read under the lock. The pair is summed within each sample before taking the median. Cleanup includes rollback and connection disposal. The probe cannot distinguish server lock wait from client or network overhead, or identify the instant at which the server releases the lock. These are component observations. They omit credential validation, issuance, durable commit, competing work and response transfer.

| Engine and profile | Sample | Lock | Read 1 | Read 2 | Pair | Cleanup |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| PostgreSQL small | First | 24.538 | 38.141 | 3.826 | 41.967 | 9.892 |
| PostgreSQL small | Median | 2.534 | 5.517 | 3.974 | 9.491 | 1.476 |
| SQL Server small | First | 53.220 | 51.999 | 7.662 | 59.661 | 13.958 |
| SQL Server small | Median | 2.044 | 6.256 | 5.562 | 11.818 | 2.101 |
| PostgreSQL population | First | 24.277 | 51.344 | 15.288 | 66.632 | 10.014 |
| PostgreSQL population | Median | 1.932 | 16.991 | 13.921 | 31.279 | 1.231 |
| SQL Server population | First | 35.248 | 105.550 | 45.222 | 150.772 | 12.210 |
| SQL Server population | Median | 1.373 | 38.133 | 40.169 | 94.896 | 2.469 |

Across five repeats, pairs ranged from 8.993 to 10.449 ms on small PostgreSQL and 8.103 to 18.115 ms on small SQL Server. The population ranges were 30.430 to 32.786 ms and 70.193 to 118.551 ms respectively. At 50 exchanges per second, a single shared lock leaves an average of 20 ms per exchange for **all** serialized work before competing writers. Every population repeat on this worker exceeded that allowance for the two reads alone. Neither a small result set nor quota headroom demonstrates the required throughput. The effects of near-full machine history, actual request contention and the reference deployment remain unmeasured.

The process and database observations bracket all six samples, including scope creation and teardown. On the population run PostgreSQL took 354.518 ms elapsed with 222.710 ms driver CPU and 2,616,632 allocated bytes. SQL Server took 789.896 ms elapsed with 567.101 ms driver CPU and 4,183,008 allocated bytes. PostgreSQL reported six block reads, 17,838 hits, zero temporary bytes and zero deadlocks. SQL Server reported zero file read bytes, 32,768 file write bytes and four milliseconds of write stalls. Counter visibility can lag work. Zero physical reads can coexist with repeated access to cached data.

## T013 · Work behind each result

The [collector](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityCommand.cs) records three selects on one additional runtime pass outside the timed series. It checks the expected table and aggregate for each role. The governance transaction rolls back before the fixture observer replays the selects, including typed parameters, on its own connection. The plans reflect that replay under fixture administrator permissions. They can differ from a runtime plan under contention. Retain only summary numbers.

The [summary](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityPlan.cs) counts physical operator labels containing Scan, Seek or Sort. PostgreSQL includes index scans in Scan. Executions and rows are separate maxima across operators. The maximum rows column estimates the largest observed row count for any one operator. PostgreSQL uses actual rows plus rows removed by filter, multiplied by loops and rounded. Per-loop averages can lose precision. SQL Server sums the greater of reported rows read and rows returned on each thread for that operator. Neither figure counts total work, distinct tokens or physical reads.

| Engine and profile | Query | Root rows | Operators | Scan | Seek | Sort | Max executions | Max rows |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| PostgreSQL small | Authorizations | 1 | 8 | 3 | 0 | 0 | 1 | 1 |
| PostgreSQL small | Token totals | 1 | 9 | 3 | 0 | 0 | 1 | 54 |
| PostgreSQL small | Other metadata | 0 | 8 | 3 | 0 | 0 | 1 | 54 |
| SQL Server small | Authorizations | 1 | 7 | 1 | 2 | 0 | 1 | 1 |
| SQL Server small | Token totals | 1 | 10 | 1 | 2 | 0 | 27 | 54 |
| SQL Server small | Other metadata | 0 | 7 | 1 | 2 | 0 | 1 | 54 |
| PostgreSQL population | Authorizations | 1 | 8 | 3 | 0 | 0 | 1 | 1 |
| PostgreSQL population | Token totals | 1 | 9 | 3 | 0 | 0 | 1 | 10000 |
| PostgreSQL population | Other metadata | 0 | 8 | 3 | 0 | 0 | 1 | 10000 |
| SQL Server population | Authorizations | 1 | 7 | 1 | 2 | 0 | 1 | 1 |
| SQL Server population | Token totals | 1 | 12 | 3 | 0 | 2 | 1 | 10000 |
| SQL Server population | Other metadata | 0 | 10 | 3 | 0 | 3 | 1 | 10000 |

For both engines the largest operator count by rows rose from 54 to 10,000 in **each** token query, including the metadata query that returned nothing. SQL Server also changed its observed plan from seeks and scans to scans and sorts. PostgreSQL retained the same counts of operator labels. Both queries return little data even as the observed work grows with the historical population. The two budget checks around issuance each run both queries.

The fresh population series again exceeded 20 ms on every repeat. The PostgreSQL pair median was 37.685 ms, up from 12.564 ms on the fresh small fixture. SQL Server measured 71.421 ms and 10.096 ms respectively. Driver allocations for all six samples remained similar on the small and population datasets, 2,705,688 and 2,619,304 bytes for PostgreSQL and 4,399,912 and 4,195,816 for SQL Server. PostgreSQL reported eight block reads and 17,836 hits on the population. SQL Server reported no file reads and 28,672 bytes written. These counters include neither the extra capture pass nor the replay. They give no estimate of the cost of a full machine pool.

### Work remaining under the shared lock

1. [Admission](../../src/backend/IdentityPlatform.AuthServer/Features/Protocol/ManagedApplications/ManagedTokenAdmission.cs) takes a governance lock for a first credential and catalogue decision, then commits its transaction.
2. [Issuance](../../src/backend/IdentityPlatform.AuthServer/Features/Protocol/ManagedApplications/MachineIssuance.cs) takes the same governance lock again. It repeats [current authority checks](../../src/persistence/IdentityPlatform.Infrastructure/Features/Applications/MachineGrant.cs), reads the budget, dispatches native signing and persistence and seals the response. It stores original catalogue references, updates the registration watermark and writes and verifies the audit intent.
3. Still under the second lock it rechecks authority and the budget, verifies exactly one additional machine token and the signed output, resolves references and commits. For the secret profile each of the three grant reads can include native client secret validation. The assertion path has its own current-key checks. The two budget reads account for only part of this serialized work.

A second issuer shares this lock. Measure both lock waits and hold times under concurrent writers before changing concurrency. Prioritize eliminating repeated history scans with transactionally reconciled accounting. Any replacement must detect missing or inconsistent state, include retired and revoked rows, preserve exact profile classification and roll back together with issuance. Recheck native credentials and current authority around issuance until an equivalent design is verified. Do not trade away those checks or prune retained rows to reduce latency.
