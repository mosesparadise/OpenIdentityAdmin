# T007 · Native dataset diagnostics · 26 December 2026

[Reproduction](quickstart.md) · [Scenario 1](spec.md) · [Verification](verification.md) · FR-01/12/17, NFR-02/03/08

## Scope

The [Aspire test](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Bootstrap/Capacity/CapacityDatasetTests.cs) ran on one Linux x64 worker reporting an AMD EPYC 7763, four CPUs and 16 GiB shared, Docker 28.4.0 with vfs, .NET SDK 10.0.405 Debug. Each profile ran PostgreSQL 18.6 then SQL Server 2022 (16.0.4295 as reported by the driver), sequentially. Each lease reported 42 applied Platform migrations. Both connection strings disable pooling. No manual statistics updates, cache flushes or plan hints. No HTTP, sign-in, forwarding worker or live client traffic ran.

## Native rows and storage

Values below come from the repeat run with execution counts enabled. Both engines returned the listed logical counts. SQL Server bytes are used pages across partitions and indexes multiplied by 8,192. PostgreSQL uses total relation size, including indexes and TOAST. Totals exclude unrelated tables, transaction logs, database free space and container storage. Allocation and compression differ by engine.

| Table | Small rows | Population rows | PostgreSQL population bytes | SQL Server population bytes |
| --- | ---: | ---: | ---: | ---: |
| AspNetUsers | 257 | 100,000 | 30,498,816 | 61,792,256 |
| OpenIddictApplications | 27 | 5,000 | 2,039,808 | 4,440,064 |
| ApplicationPolicy | 27 | 5,000 | 1,097,728 | 1,933,312 |
| OpenIddictTokens | 54 | 10,000 | 5,316,608 | 13,131,776 |
| SecurityAuditIntent | 5,346 | 990,000 | 529,448,960 | 775,839,744 |
| Total | 5,711 | 1,110,000 | 568,401,920 | 857,137,152 |

Small-profile totals were 3,375,104 and 4,292,608 bytes respectively. The journal accounts for over 90% of measured population bytes on each provider. The policy count is separate from the number of clients. There were no authorizations. All token rows were revoked and expired.

## Population reads

Times are single runtime measurements in milliseconds on two fresh fixtures. The second run added maximum execution counters. Plans came from a separate administrator replay in that run. Counts are root rows including lookahead, total physical operators, labels containing Scan, Seek or Sort, and the largest actual execution count of one operator. PostgreSQL reports loops. SQL Server sums actual executions across threads for each operator. Native labels differ, including PostgreSQL index scans.

| Engine | Read | First ms | Repeat ms | Rows | Operators | Scan | Seek | Sort | Max executions |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| PostgreSQL | First page | 835.58 | 402.90 | 26 | 4 | 2 | 0 | 1 | 1 |
| PostgreSQL | Final page | 769.21 | 232.22 | 25 | 4 | 2 | 0 | 1 | 1 |
| PostgreSQL | Journal | 44.03 | 29.30 | 26 | 2 | 1 | 0 | 0 | 1 |
| SQL Server | First page | 51.47 | 58.29 | 26 | 7 | 1 | 1 | 1 | 26 |
| SQL Server | Final page | 72.67 | 56.18 | 25 | 7 | 1 | 1 | 1 | 5,000 |
| SQL Server | Journal | 33.54 | 37.86 | 26 | 4 | 0 | 2 | 0 | 26 |

Both initial PostgreSQL catalogue observations exceeded 500 ms. The repeat plans showed no repeated operator execution. The reason for the variation remains unresolved. SQL Server's deepest catalogue page showed a large increase in executions relative to the first page. Keep the page mix and provider separate when measuring sustained traffic. Neither the component samples nor the privileged replay establish an authenticated latency percentile or production capacity.
