# Historical migration control

[Original contract](../012-database-provider-plugins/contracts/provider.md) · [Previous audit](../082-issuer-capacity/fixture.md) · [Verification](verification.md)

## Maintenance decision

Keep the old implementation at `38eb41e06d40b6addbe57e3af839f912645e6dea`, tree `285c2ce583ded4d44d2af9fdb8f6862a8521cb21`. Its child process invokes the old registration methods, migrates both logical stores and creates the test records with the original managers. The current migrator must then upgrade those same physical databases twice. Retain the original source, lock files and delivery history. Prepare separately reviewed .NET 10 patch inputs under the [existing dependency maintenance approval](../../docs/approval.md). This keeps the historical implementation in the test.

The old graph still reports 18 native audit warnings, covering the same four approved combinations on five affected projects. Its exception ends at 00:00 UTC on 9 January 2027. Require a fresh all-dependency audit with zero exceptions for the serviced build. The old exception cannot authorize a warning in any new graph. No database export, new historical source revision, advisory suppression or waiver renewal is needed for the proposed approach.

## Before servicing

The comparison must distinguish fresh database generation from an in-place upgrade. A new EF runtime records its own writer version when creating a database. Record that difference for fresh databases and require every original history row to survive an upgrade unchanged. Never rewrite an observed version. The [ordinary test](../../tests/persistence/IdentityPlatform.Persistence.Tests/Features/ProviderCompatibility/MigrationCompatibilityTests.cs) compares state within one physical database. Separately compare the starting population and every provider-specific history ID across builds. Use fixed synthetic names, disposable credentials and private evidence only.

### Reference observations on 2 January 2027

The original producer wrote eight Platform and two Session migration records on each engine. Every writer version was `10.0.12`. The ordered IDs matched the historical migration designer filenames independently. There were 36 tables and 15 total data rows including the histories. The five other populated tables each contained one row.

- Identity held a disabled user with no password hash. The public OpenIddict application had no secret.
- The session store held a valid synthetic refresh entry linked to the disabled subject.
- The admission and governance records were at revision zero. The bootstrap flag was false and the authority revision was zero.
- All other tables were empty.

| Engine | Columns | Constraints | Key columns | Checks | References | Index query rows |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| PostgreSQL 18.6 | 270 | 231 | 61 | 174 | 21 | 81 |
| SQL Server 2022 | 270 | 80 | 61 | 23 | 21 | 107 |

The six catalogue queries are those in [DatabaseSnapshot](../../tests/persistence/IdentityPlatform.Persistence.Tests/Features/ProviderCompatibility/DatabaseSnapshot.cs) and the compatibility test. Compare within each provider. Index query row counts do not imply an equal number of indexes. The following SHA-256 values cover the original ordered history only. Encode the two arrays of string pairs in Platform then Session order with compact JSON, no whitespace and UTF-8 without a byte order mark or final newline.

| Engine | History SHA-256 |
| --- | --- |
| PostgreSQL | `496a6a33ce3944ef014bf66c3c6f16f0b6968cf76c92ebbddf84265ae7f598cb` |
| SQL Server | `2e5d9635cf333cc999b446ed1ccff112578341061c101417fb3d6f58e51883a0` |

On a second disposable database per engine, all six catalogue results, migration rows and stable values matched. Exactly five generated fields varied per engine. These were the user's security and concurrency stamps, the application's ID and concurrency token and the session entry's concurrency token. All were populated in both observations. This comparison identifies variability across new databases only. Within one database all five fields remain part of the upgrade check.
