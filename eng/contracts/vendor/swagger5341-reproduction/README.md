# Exact Swagger 5.34.1 asset provenance

This directory retains the original independent review receipt, the inspected build and inventory scripts, the full component inventories (gzip-compressed JSON), and every decoded NuGet resource binding. It contains no vendor executable asset or dependency archive. Paths inside the original receipts identify the isolated review workspace; immutable retrieval paths below permit a new workspace to recover the same inputs.

- Build source: https://github.com/swagger-api/swagger-ui/tree/2d2d0b07b87beb4de38f99c6fcc813383e3f4dd9
- Source archive: https://codeload.github.com/swagger-api/swagger-ui/tar.gz/2d2d0b07b87beb4de38f99c6fcc813383e3f4dd9
- Original lock: `package-lock.json` at that commit, SHA-256 `176e42b775a0410dd2088e1920bebf11c3dfc6ed788cec2126de66529a42b3ac`.
- Original build: https://github.com/swagger-api/swagger-ui/actions/runs/41062195403/job/124084467086
- Original retained artifact: https://api.github.com/repos/swagger-api/swagger-ui/actions/artifacts/12982281623/zip , SHA-256 `02040b673a981d1688941de34c3daaa17dcfd44f5d837704362927e983d35811`. GitHub authentication and upstream retention can affect later availability.
- Official npm archive: https://registry.npmjs.org/swagger-ui-dist/-/swagger-ui-dist-5.34.1.tgz , SHA-256 `8e7286de0230e431fc8a5a75490d28117af3d0c306413b6f9e17f7bb55045fb6`.
- Official NuGet archive: https://api.nuget.org/v3-flatcontainer/swashbuckle.aspnetcore.swaggerui/11.0.1/swashbuckle.aspnetcore.swaggerui.11.0.1.nupkg , SHA-256 `740e1fdd080b3f66133e66313c97fc52aaf3efeca95770cf9a17e7db78e92067`.
- NuGet wrapper/postinstall source: https://github.com/domaindrivendev/Swashbuckle.AspNetCore/tree/5e0111cb0742acd1fea0cbbf32d2aa5e8b67a3cb

The successful isolated reconstruction used Node 24.22.1 and npm 11.19.1. The original scripts remain unchanged for their recorded hash bindings. Use the portable staging helper with an existing Git repository containing the pinned upstream commit, the downloaded official npm archive, and a destination that does not yet exist:

```sh
python prepare.py /chosen/new/scratch --source-repository /path/to/swagger-ui --npm-archive /path/to/swagger-ui-dist-5.34.1.tgz
```

The helper refuses existing destinations, verifies the npm and lock digests, reads source from the exact Git object, and copies the scripts with only their historical absolute scratch prefix replaced. It constructs the reference ZIP from the verified official npm assets, so artifact expiration does not prevent replay. It performs no network, installation or build operation. Relative `./source` imports resolve from the new scripts' directory. Choose a destination whose parent exists. Do not run the historical scripts directly or change the original lock.

From `source`, install the locked inputs using `npm ci --ignore-scripts --no-audit --no-fund --cache ../npm-cache`. Run `node rebuild.cjs`, then `node rebuild-other.cjs standalone`, `node rebuild-other.cjs stylesheets`, and `node rebuild-other.cjs core` from the scratch root. These commands execute inspected upstream build configurations, not package lifecycle, publishing or release scripts. The scripts change only output location, diagnostic stats collection and the four already-observed volatile build-information constants. The stylesheet's `*zoom` to `zoom` transformation is the exact upstream build step. No resulting JavaScript bytes are patched.

Run `python /path/to/this/prepare.py /chosen/new/scratch --verify-only` to compare all four output digests to `feasibility-receipt.json`; all four were byte-identical in this review. The npm archive supplies the same reference assets if GitHub's original artifact has expired. The legacy core JS and CSS in NuGet additionally remove source-map directive text using the pinned Swashbuckle postinstall transformation; `delivered-assets.json` binds those resulting bytes. Only bundle JS and CSS enter the selected protected Swagger HTTP allowlist.

Run `python inventory.py bundle`, `python inventory.py standalone`, and `python inventory.py core` against the corresponding emitted stats. The script verifies each actual module input against integrity-checked npm tarball content in the specified npm cache. If a modern npm cache does not retain a required tarball, retrieve its exact `resolved` URL from the retained component inventory and verify the recorded integrity before supplying it to the cache. The original review verified every required tarball. The compressed inventory also retains all 91 fresh stylesheet source identities and hashes; 54 belong to tachyons-sass 4.9.5. This CSS proof uses the newly generated matching map. The stale published JavaScript map is never used.

The complete retained inventories distinguish emitted package instances, source files, generated runtime/ignored shims, and legacy external declarations. Some upstream lock entries omit integrity; their exact versions, current registry integrity, actual input-file equality and byte-identical outputs are recorded explicitly. Registry provenance signatures were not independently verified. Notices and live advisory findings are separate, hash-bound records in the parent directory. Reconstruction alone does not authorize an HTTP route or production/public distribution.
