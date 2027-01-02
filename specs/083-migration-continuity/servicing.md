# Historical source with serviced dependencies

[Original control](baseline.md) · [Preparation](../../scripts/prepare_provider_baseline.py) · [Provider guide](../012-database-provider-plugins/quickstart.md) · [Verification](verification.md)

## What the build uses

The implementation remains the one at `38eb41e06d40b6addbe57e3af839f912645e6dea`. This build runs the pre-provider migration code in its own process. The original wrapper, historical sources, generated migrations and old locks remain intact. Separate [version inputs](../../eng/IdentityPlatform.ProviderCompatibility.Baseline/Servicing/Packages.props) and [per-project locks](../../eng/IdentityPlatform.ProviderCompatibility.Baseline/Servicing/Locks.targets) apply only during preparation.

| Input | Servicing decision |
| --- | --- |
| ASP.NET Core Identity EF, EF Core, SQL Server EF provider, design package, hosting, EF health checks and PKCS | Pin the direct packages to 10.0.16. The graph resolves Identity Core and EF Relational to 10.0.16. |
| BCL Cryptography | Pin 10.0.16 directly for the historical Infrastructure project. |
| SQL client and native runtime | The SQL Server EF provider brings SQL client 6.1.8 and SNI runtime 6.0.3. |
| Npgsql EF provider and OpenIddict | Preserve 10.0.3 and 7.7.1 respectively. Preserve the historical manager behavior. |

Every preparation requests locked mode, forced restore without the HTTP cache, all dependencies, low severity and warnings as errors. Any restore diagnostic blocks the build. The time-dependent warning allowance has been removed. The [old exception](../../docs/approval.md) is historical and cannot authorize this graph. Do not restore the old package set as a fallback.

The build creates a new output directory under the existing historical coverage boundary. It isolates intermediate files and compiles only after checking the audit. The launch manifest identifies the old source and the SHA-256 of the eight servicing files. The digest covers the compact, sorted JSON map of filenames to lowercase SHA-256 values of file bytes. The launcher requires the reviewed digest and every output file. Treat this as a local consistency check. An independent custodian must establish the trustworthiness of the build system and evidence.

## Cross-build comparison

Fresh native trials on both engines started with the same 36 tables, 15 data rows, six complete catalogue results, migration IDs and fixed synthetic values as the [original trials](baseline.md). The same five generated fields varied. All ten new history records on each engine identified writer `10.0.16` in place of `10.0.12`. No other differences were observed. Checks within each physical database retained every starting history row, including its actual version, and the second upgrade was idempotent. The serviced run alone cannot evidence a database originally created by EF 10.0.12. Retain the original trials.

| Fresh serviced store | Ordered history SHA-256 using the original encoding |
| --- | --- |
| PostgreSQL 18.6 | `03590e4755596ea97d9691ed445b792bdf7add749dbddd03dfd4dd270ba8dab2` |
| SQL Server 2022 | `198179bb7ce204e6bfa3a3de4fb21c3e7ac72c158a4f0e3e689ac7bff323c674` |
