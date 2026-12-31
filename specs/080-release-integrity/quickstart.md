# Reproduce M09-E checks

[Scope](spec.md) · [Release preparation](../077-release-packaging/quickstart.md) · [Verification history](verification.md)

Use a clean trusted checkout and an isolated Linux runner. Keep original artifacts and deployment evidence in protected storage outside the checkout. Test data and rehearsal keys must be disposable.

## Managed release inventory

Run `python3 scripts/test_release_inventory.py` from the checkout. The normal [five-host preparation](../077-release-packaging/quickstart.md) also checks the actual release and writes `product-managed.json` in the private parent directory alongside the image receipt. Use a fresh workspace for each run. Never overwrite an earlier candidate. Keep the matching NuGet restore cache available in the standard location or under `NUGET_PACKAGES`.

For a separate comparison, set `CANDIDATE` to the five-host directory and take `REVISION` and `RELEASE_SHA256` from the independent publication record. Use the repository containing that exact commit.

```sh
PYTHONPATH=scripts python3 - <<'PY'
import os
from pathlib import Path
from product_release import managed
report = managed.inventory(Path(os.environ['CANDIDATE']), os.environ['REVISION'], os.environ['RELEASE_SHA256'])
for role, host in report['hosts'].items():
    print(role, len(host['components']), sum(len(component['files']) for component in host['components'].values()))
PY
```

The JSON records each host root, resolved dependency edges and the SHA-256 of each distributed binary. NuGet entries have two SHA-512 values. `nugetContentHash` is the locked content hash checked against the dependency manifest and restore metadata. `archiveSha512` identifies the actual restored package archive, including any signing material. These values can differ. The check compares each NuGet binary with its exact archive entry and accounts separately for project outputs. It relies on a trusted locked restore and build environment. It does not authenticate upstream publishers, determine which files load at runtime or establish redistribution permission.

The host root uses the published dependency edges and the lock's direct package and project declarations. The checker compares non-root edges with locked dependencies present in the published graph. The full dependency review still includes build and test inputs, which may be absent from this distribution.

## Browser and generator dependencies

Run `python3 scripts/test_release_javascript.py`. After the usual pinned, reviewed npm installs, run `npm run check` in each Admin frontend project and `npm test` in the UI project. The UI check compares all generated assets and `tooling/bundle-inputs.json` with a production build. Regenerate both with `npm run build` when the reviewed bundle changes.

Release preparation writes `product-javascript.json` for the committed revision. Each lock path identifies a resolved package, its dependency paths, optional platform restrictions, license expression and SHA-512 from the reviewed registry integrity field. The contract generator's overrides for Redocly, minimatch and js-yaml must match its compatibility record. Exact versions are checked here. npm handles range resolution and installed-tree checks remain part of frontend verification.

`browser-script` means the package contributed bytes to the production JavaScript according to esbuild. `browser-css` covers Tailwind's preflight and theme. Both require a matching notice header. The notices also credit some type dependencies. `toolchain` covers other locked candidates, including optional platform packages that may be absent on a given runner. For dependencies bundled inside a tool archive with no separate lock entry, `bundledRanges` records the declarations. Those ranges do not identify independently verified versions.

## Published browser resources

Run `python3 scripts/test_release_browser.py` and `python3 scripts/test_contract_supply_chain.py`. For a retained build, use the managed comparison above and call `browser.inventory(Path(os.environ['CANDIDATE']), report)` after importing `browser` from `product_release`. Use the complete in-memory managed result. During preparation the private report is `product-browser.json`.

The release check reads embedded bytes from the issuer and BFF, including the UI's notices and legal comments. The original build also verifies the seven localization resources against build intermediates. The later comparison requires those names and the same publication digest. It separately checks Scalar and Swagger UI against their committed wrapper archives, managed package records, encoded resources, reviewed component inventories and published viewer notice sections. Only the five protected vendor resource paths carry the reviewed decoded hashes and lengths. The two additional Swagger UI resources are packaged with the assembly. Their encoded hashes do not imply that the middleware serves them.

The protected viewer tests check HTTP behavior separately. Neither management API v1, BFF v1, the shared OpenAPI documents nor either viewer's access policy changes here. The chosen license fields reflect the reviewed attribution record. Redistribution clearance remains with the release owners.

## Product runtime and operating system

Use a Linux runner with Docker, util-linux `prlimit` and the release SDK. Run `python3 scripts/test_release_system.py`, `python3 scripts/test_inspect_images.py` and `python3 scripts/test_release_images.py`. The standard release preparation independently checks all five application images and retains `product-system.json`. To repeat against the same private image receipt, use the [package verification steps](../077-release-packaging/quickstart.md).

The product image inspector never starts its containers. It verifies each image ID, labels, layers and command, compares `/app` with the release, then reads `/usr/lib/os-release`, `/var/lib/dpkg/status` and `/usr/share/dotnet`. It compares the Ubuntu release and package metadata digests and the canonical list of runtime paths, file modes and SHA-256 hashes with `scripts/product_release/aspnet-inventory.json`. All five results must agree. The client limits temporary archive writes. Inspection fails if the configured size or entry limits are exceeded.

For a base upgrade, verify the new image and layer pins independently. Use `system.collect` and `system.fingerprints` from `product_release` with `inspect_images.command` and the updated pin on a never-started, read-only base container with networking disabled. Compare version, package, license and runtime changes before committing a reviewed baseline. Remove only the container created for that inspection. Do not derive the baseline from a product image being checked.

The installed dpkg records describe package versions and architecture. They cannot verify each operating system file or identify every unpackaged binary. The base digest, layer check and build procedure remain necessary. External databases and services require their own deployment evidence.

## External deployment inventory

Run `python3 scripts/test_release_external.py`. Release preparation writes `product-external.json`. The two digest-pinned AppHost images identify the installation exercises only. A deployment uses either PostgreSQL or SQL Server for both separate stores. All 16 deployment observations start missing. Record one private profile per deployment. For provider parity, reconcile two independent profiles for the same release.

| Component IDs | Responsible role | Evidence to review |
| --- | --- | --- |
| `platform`, `adminsessions` | OPS | Engine build, edition, store identity, isolation, permissions and support status |
| `hosting`, `tls`, `trusted-proxy` | OPS | Host, runtime, orchestrator, termination point and edge appliances. Check [proxy restrictions](../077-release-packaging/quickstart.md#configure-a-single-trusted-https-proxy). |
| `secrets`, `issuer-keys`, `data-protection`, `bff-credentials` | SEC, AUTH, API | Vault, protection mechanism, key lifecycle and recovery dependencies. Include no key material. |
| `backup`, `logging`, `telemetry-export`, `evidence-storage` | OPS, SEC | Backup, restore, collector, retention and restricted storage services |
| `recovery-mail`, `external-oidc`, `audit-delivery` | DATA, AUTH | SMTP, upstream authorities and delivery targets. Check each configured processor, location and retention agreement. |

Keep the profile, receipts and sources outside the repository in a private directory (0700, files 0600). Start with the following in an empty private directory, using the absolute path to the release's external report and a separately verified hash of the deployment configuration. This example writes a gap report for PostgreSQL.

```sh
umask 077
python3 - "$EXTERNAL_REPORT" "$CONFIGURATION_SHA256" <<'PY'
import json, sys
from pathlib import Path
report = json.loads(Path(sys.argv[1]).read_bytes())
profile = dict(schema=1, revision=report['revision'], release=report['release'], provider='PostgreSql',
               configuration=sys.argv[2], components=dict.fromkeys(report['components']))
with open('deployment.json', 'x') as stream:
    json.dump(profile, stream, sort_keys=True)
PY
```

Keep a component null until observed. For each observation save the bounded, sanitized source as `<component>.source` and a JSON receipt as `<component>.evidence`. Each file must be nonempty and at most 1 MiB. List every contributing vendor, version, image or service revision and nested dependency in the source. Include references to protected originals for multiple instances or large inventories. Use the exact following fields.

- Copy `revision`, `release`, `provider` and `configuration` from the profile. Use `PostgreSql` or `SqlServer`. Set `component` to the exact ID and `source` to the lowercase SHA-256 of the source file.
- For `state` equal to `present` set `product` and `version` to lowercase identifiers. Use exact versions or immutable service revision identifiers. For the stores use `postgresql` with a major.minor version or `sqlserver` with the four-part product build. An optional suffix beginning with `+` identifies a build.
- Only entries marked conditional can use `state` equal to `disabled` with JSON null for both `product` and `version`. Supply the reviewed configuration decision and evidence of inactivity. Disabled mail requires a separate FR-07 disposition.

Replace each corresponding null in `components` with the SHA-256 of its receipt. Have the custodian retain the completed profile digest independently. From the checkout run

```sh
python3 scripts/check_deployment.py "$PROFILE_PATH" "$REVISION" "$RELEASE_SHA256" "$PROFILE_SHA256"
```

Exit 1 means invalid or unavailable evidence. Exit 2 lists outstanding components. Exit 0 confirms record coverage and digest agreement. All results require manual review of the original sources, isolation, support, service states and deployment identity. An inventory check alone cannot establish deployment readiness.

## CycloneDX release bill of materials

Run `python3 scripts/test_release_sbom.py`. Standard preparation writes `product.cdx.json` in CycloneDX 1.6 JSON format alongside seven private `product-*.json` reports. The release component names the source revision and binds each report and the release manifest by digest. Rebuilding from the same inputs produces the same bytes. Given `REPORTS` pointing at a trusted private preparation directory, check consistency from the repository root with

```sh
PYTHONPATH=scripts python3 - <<'PY'
import os
from pathlib import Path
from product_release import sbom, contents
folder = Path(os.environ['REPORTS'])
reports = {key: contents.read(folder / f'product-{key}.json') for key in sbom.SOURCES}
document = contents.read(folder / 'product.cdx.json')
sbom.verify(document, reports)
print(len(document['components']), 'component entries')
PY
```

Preparation checks the graph and compares the stored document to a fresh rendering from verified inputs. Re-reading files together checks consistency only. Authenticate the evidence set separately before relying on it. For independent schema validation, use the [CycloneDX 1.6 schema directory](https://github.com/CycloneDX/specification/tree/1.6/schema) with a draft 7 validator. Resolve `spdx.schema.json` and `jsf-0.82.schema.json` locally. Keep the private bill offline.

- Each container references the common base and its own .NET application graph. The same NuGet package can have different resolved dependencies in two hosts. Use the package URL for identity and the BOM reference for the occurrence. The SHA-512 is the restored package archive digest. Project hashes identify the principal DLL.
- Browser components identify bundled assets, delivered JS and CSS dependencies, viewer wrappers and the embedded viewer package records. Viewer and UI occurrences remain distinct even when versions agree. A UI archive digest does not attest to the viewer's build. Build-only and optional npm candidates remain in the JavaScript report.
- The OS inventory describes installed dpkg packages. The two shared framework versions, host and notice files link to the hashed system report with the full runtime tree. Docker image IDs identify local configuration objects. They are distinct from registry manifest digests.
- The composition stays incomplete. The product report omits unobserved deployment services, exercise database images and transitive relationships without verified edges. Preserve the external profile and [review its gaps](#external-deployment-inventory) alongside it. A release bill alone cannot establish full deployment coverage.

## Build provenance

Follow the [build definition and independent comparison](provenance.md). Preserve the three original anchors under separate custody.

## Distribution license and notice reconciliation

Run `python3 scripts/test_release_licenses.py`. Release preparation writes `product-licenses.json` alongside the other protected reports. It is the seventh inventory and receipt file and brings the [provenance statement](provenance.md) to 14 subjects. Check it against the original release, signed statement and committed [NuGet policy](../../eng/license-policy.json). The repository-wide license scan also checks build and test inputs.

| Component | Evidence and remaining check |
| --- | --- |
| NuGet | For every shipped identity, compare host membership, original archive SHA-512, package metadata and declaration or approved file digest. Archive member names and SHA-256 values identify possible notice text. Review each against the exact version, copyright, modifications and redistribution channel. |
| Admin UI | Compare embedded notices and legal-comment hashes with the committed production assets. Check each credited section and keep the normalized text hash for each bundled dependency. Retain the complete original files for distribution. |
| Scalar and Swagger UI | Reconcile the two managed wrappers and all bundled package choices with the reviewed notice manifest. Inspect the per-package section digests in `product-browser.json` and the full published `viewers.txt`. |
| Runtime and OS | Match both runtime documents by digest against `product-system.json`. The Ubuntu package list remains pending until the actual copyright, license and any source obligations are reviewed. |
| External dependencies | Check the [operator profile](#external-deployment-inventory) for engine editions, third-party service terms and any separately supplied software. |

`archiveNoticeCandidates` is a filename-based index. A hit is not proof of complete attribution. A missing hit requires examination of the upstream material. The obligation codes are review prompts. File exceptions preserve the reviewed disposition and original file hash. No inferred SPDX identifier is assigned to a file-only declaration. Preserve the applicable text in a separately reviewed distribution package and bind any packaging changes to a new build.

Review the [open redistribution decisions and owners](redistribution.md) before proposing any release channel.

Use the [response evidence procedure](response.md) to reconcile private vulnerability intake, deadlines and independent retests.

## Trace personal data

Start with the [flow and table inventory](data-flows.md). Compare the two snapshots for each provider and follow the configured recipients, including queues and off-host copies. Reconcile the private deployment record whenever the schema or processing changes.

Run from the checkout root. This inventory check compares schema-qualified table names. It cannot verify field use, off-host copies or the running database.

```python
from collections import Counter
from pathlib import Path
import re

mapped = []
for line in Path("specs/080-release-integrity/data-flows.md").read_text().splitlines():
    if "Tables in " in line:
        schema = line.split("`")[1]
    if line.startswith("| ") and " · " in line.split("|")[1]:
        mapped.extend((schema, name) for name in line.split("|")[-2].split())

for provider in ("PostgreSql", "SqlServer"):
    root = Path("src/migrations/IdentityPlatform.Migrations." + provider)
    tables = set()
    for snapshot in root.glob("*/*ModelSnapshot.cs"):
        for name, schema in re.findall(r'\.ToTable\("([^"]+)", "([^"]+)"', snapshot.read_text()):
            tables.add((schema, name))
    if len(tables) != 83 or Counter(mapped) != Counter(tables):
        raise SystemExit(f"Review {provider} tables and update the map")
    print(provider, len(tables))
```

For the daily [schedule and hold review](retention.md), use the independent inventory pin and the current UTC observation date.

Check the [evidence custody register](custody.md) against its separately retained pin and a frozen private directory.
