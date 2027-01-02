# T017 · Frozen migration fixture reassessment

[Authority](../../docs/approval.md) · [Provider compatibility](../012-database-provider-plugins/quickstart.md) · [Active task](tasks.md) · [Evidence](verification.md)

**Keep the current expiry at 00:00 UTC on 9 January 2027.** The 2 January review still found the four approved package and advisory combinations. No additional findings were observed in the isolated restore. Engineering recommends retiring this dependency on the historical executable. No replacement, exception extension or authorization to use it after expiry is recorded here.

## Inputs and scope

Reviewed at `60ae3cacd14ac2842e2962594e7d6cf23f04153b` on Linux x64 with .NET SDK 10.0.405. The [preparation](../../scripts/prepare_provider_baseline.py) used a clean detached checkout at `38eb41e06d40b6addbe57e3af839f912645e6dea`, tree `285c2ce583ded4d44d2af9fdb8f6862a8521cb21`. The wrapper project, entry point, [producer](../../eng/IdentityPlatform.ProviderCompatibility.Baseline/Features/CompatibilityProducer.cs) and baseline lock match the provider introduction at `f8539bf5`. The [package properties](../../eng/IdentityPlatform.ProviderCompatibility.Baseline/Directory.Packages.props) import the historical central file and preserve the wrapper's EF Core Relational 10.0.12 declaration for the historical build. The ordinary wrapper lock is separate.

The test starts the previous implementation in its own child process. The old signatures must be present. It migrates disposable databases and creates a fixed disabled user, a public application and synthetic session state. Run only with isolated temporary databases, fixed synthetic names and disposable access. Exclude public listeners, real users, production connections, release packages and reuse as an operational tool. Isolation narrows exposure. It cannot establish that affected dependencies are safe.

## Locked graph and runtime

The forced locked restore bypassed the HTTP cache and audited all dependencies down to low severity. The [reviewer](../../scripts/frozen_producer_audit.py) checks native diagnostics before build. The table counts resolved package entries within each project. Package IDs, versions and content hashes matched each lock against the corresponding assets. Project references are excluded.

| Project | Packages | Warnings | Lock SHA-256 |
| --- | ---: | ---: | --- |
| Compatibility wrapper | 72 | 4 | `5dae77f887d69dbbb6168ceb260f795880430a297738a3a8a6fd63b068b46249` |
| Core | 0 | 0 | `03eeadc5ef377c17f787ab65f41fb4c8a9c936bb7f7f4171111fdeec8a81cb46` |
| Infrastructure | 36 | 2 | `aa14e5b17dc7fdc4b3f6b132daa7359b3fb1c2504df3fe22629df993e103e1be` |
| PostgreSQL migrations | 59 | 4 | `5e8b8a644b70430717fcc7ca9a8c5f56370f2efe579d05927dfcd4beddb942f9` |
| SQL Server migrations | 59 | 4 | `5e8b8a644b70430717fcc7ca9a8c5f56370f2efe579d05927dfcd4beddb942f9` |
| Migrator | 92 | 4 | `58246506318e7c382a30918885d77ab5f981235def92647588e75a51284357d2` |

The runtime manifest listed 35 packages, all covered by the frozen wrapper lock. No new provider implementation was present. Rehashed all 77 files totaling 88,636,326 bytes against the [bounded executable manifest](../../tests/shared/BaselineArtifactManifest.cs). The private build manifest SHA-256 was `8783d32786b8632c1432f1d795504dd46dc7fd5499bfe68873f52efc5f3c68b3`. The private audit receipt at 03:31:52 UTC had SHA-256 `6591c1d59a4f39f26ccf3a961464898d168f8ee703f9b1c57d4226eda882b608`. These identify one local preparation. Audit each preparation afresh.

## Exception boundary

| Package | Frozen version | Advisory | Severity | Affected projects |
| --- | --- | --- | --- | ---: |
| Microsoft.AspNetCore.Identity.EntityFrameworkCore | 10.0.12 | [GHSA-47j5-f64q-w7xc](https://github.com/advisories/GHSA-47j5-f64q-w7xc) | Moderate | 5 |
| Microsoft.Extensions.Identity.Core | 10.0.12 | [GHSA-47j5-f64q-w7xc](https://github.com/advisories/GHSA-47j5-f64q-w7xc) | Moderate | 4 |
| Microsoft.Extensions.Identity.Core | 10.0.12 | [GHSA-fq9x-gv3c-8fxr](https://github.com/advisories/GHSA-fq9x-gv3c-8fxr) | High | 4 |
| Microsoft.Bcl.Cryptography | 10.0.2 | [GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg) | High | 5 |

All 18 warning occurrences matched the approved rules. Applying the existing review to the captured assets with explicit calendar dates accepted those warnings on 8 January. The same five affected project reports were rejected on both 9 and 10 January. The clean Core report remained acceptable. This exercised the date predicate without changing the machine clock or running expired software. The current wrapper locks all three affected package names at 10.0.16. A separate active solution restore and advisory query reported no known vulnerable packages across 33 projects. The active license inventory covered 287 package/version pairs with the reviewed exceptions. It is not legal clearance.

## Before the deadline

Engineering should propose an independently verifiable historical input for each provider before the exception expires. One option is to preserve the old producer's synthetic database state as reviewed, immutable, provider-specific test fixtures. Bind them to the source, locked graph, engine version, preparation manifest, schema and data fingerprints. Exclude credentials, infrastructure identifiers and sensitive metadata. Validate the historical state independently before any current migration, then repeat the full same-database schema, history, data and idempotence checks on each engine. Review provenance, distribution and custody before accepting a replacement.

This would change the current requirement to run the old binary. Obtain the required decision from the owner and security reviewers before substitution. Until then the existing foundation checks remain mandatory. If the deadline arrives with findings outstanding, block affected builds. Never silence diagnostics, reuse an earlier executable to avoid a fresh audit, substitute the current migrator as its own historical witness or skip either foundation job.
