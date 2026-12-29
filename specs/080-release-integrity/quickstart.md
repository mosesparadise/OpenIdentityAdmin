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

Release preparation writes `product-javascript.json` for the committed revision. Each lock path identifies a resolved package, its dependency paths, optional platform restrictions, license expression and SHA-512 from the reviewed registry integrity field. The contract generator's two overrides must match its compatibility record. Exact versions are checked here. npm handles range resolution and installed-tree checks remain part of frontend verification.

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
