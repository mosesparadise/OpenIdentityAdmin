# Coverage inventory

FR-21/22 and NFR-11. Compare the [solution](../../IdentityPlatform.slnx), [policy](../../eng/coverage-policy.json) and [collector](../../eng/coverage.xml) with tracked files using `python3 scripts/test_coverage_gate.py`. The [scope check](../../scripts/coverage_scope.py) runs in the existing verification and browser matrices. Check [original report bounds](../../scripts/check_coverage_bounds.py) separately before claiming observed coverage.

## Product assemblies

The minimum for **each** module below is 90% lines and 80% branches. Names omit the common `IdentityPlatform.` prefix. No combined percentage can compensate for a missing module. Require the original provider, browser and contract inputs, including child process collection. Link the exact run, build manifest and measured numerators and denominators to the candidate.

| Area | Required modules | Special boundary |
| --- | --- | --- |
| Domain | Core | Exercise allow, deny and boundary paths regardless of coverage. |
| Hosts | Admin.Api, Admin.Bff, AuthServer, Worker | Shared management sources count inside each consuming assembly. See [service lifetimes](services.md). |
| Storage | Database.Abstractions, Database.PostgreSql, Database.SqlServer, Infrastructure | Preserve both provider implementations and their [native verification](providers.md). |
| Installation | Migrator | Keep command dispatch, upgrade handling and initialization in scope. |
| Development | AppHost, ServiceDefaults, Database.Hosting, Database.PostgreSql.Hosting, Database.SqlServer.Hosting | Include orchestration and provider-specific startup. |
| Samples | Sample.Api, Sample.Client | Each includes the linked sample profile. The client, issuer and BFF also compile shared browser presentation code. |

## Exclusions and other first-party work

- Two generated migration projects, PostgreSql and SqlServer, contain 98 migration/designer pairs and four snapshots at inventory time. Check Platform and Sessions separately in each. Review changes to migration bodies and build imports manually. File names alone cannot prove generation or safety. Require real upgrades and model parity on both providers.
- Exclude SDK metadata under obj. Review additional source filters or non-generated files under excluded paths. Keep handwritten startup in scope.
- Nine test projects supply assertions. BrowserInstaller, Governance.Driver and NativeClient.Driver supply tooling. CodeQuality supplies engineering checks. Extra observed driver assemblies have no product floor. The frozen compatibility producer and its copied baseline are fixtures. Its baseline directory is excluded to avoid credit for an older build.
- [Admin.Contracts](../../src/frontend/IdentityPlatform.Admin.Contracts/package.json) checks generation, TypeScript, consumers and tests. Review generated client changes against the enabled contracts. [Admin.Ui](../../src/frontend/IdentityPlatform.Admin.Ui/package.json) checks TypeScript, assets, workspace and feature behavior. Run the [browser journeys](browsers.md) as well. Both packages include handwritten code. The .NET gate supplies no numeric execution evidence for that code. Keep equivalent measured coverage and its review open.

The inventory uses tracked project declarations and the current assembly naming convention. Check evaluated build inputs, generated files, linked sources and runtime loading separately during release review.
