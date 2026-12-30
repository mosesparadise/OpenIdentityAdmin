# Rebuild the Swagger UI browser bundle

The protected documentation uses Swagger UI 5.34.1 with DOMPurify 3.5.1 and js-yaml 4.3.3. The dependency patches change the root manifest and lockfile at the reviewed upstream commit. The retained webpack configuration and original release metadata come from the [5.34.1 reconstruction](../swagger5341-reproduction/README.md). The stylesheet keeps its reviewed digest. The legacy core is built as a diagnostic because it imports DOMPurify from its host.

Use Git, curl, patch, Python 3.9+, Node 24.22.1 and npm 11.19.1. From the repository root, run the following in a new scratch directory. The staging helper checks the source lock and official reference tarball before copying any inputs.

```sh
set -eu
proof="$PWD/eng/contracts/vendor/swagger5341-dompurify351"
stage="$PWD/eng/contracts/vendor/swagger5341-reproduction/prepare.py"
scratch=$(mktemp -d)
cd "$scratch"
git init -q upstream
git -C upstream fetch --depth=1 https://github.com/swagger-api/swagger-ui.git 2d2d0b07b87beb4de38f99c6fcc813383e3f4dd9
curl -fsSLo swagger.tgz https://registry.npmjs.org/swagger-ui-dist/-/swagger-ui-dist-5.34.1.tgz
curl -fsSLo dompurify.tgz https://registry.npmjs.org/dompurify/-/dompurify-3.5.1.tgz
curl -fsSLo js-yaml.tgz https://registry.npmjs.org/js-yaml/-/js-yaml-4.3.3.tgz
test "$(node -v)" = v24.22.1
test "$(npm -v)" = 11.19.1
for build in first second; do
  python3 "$stage" "$scratch/$build" --source-repository upstream --npm-archive swagger.tgz
  (cd "$build/source" && patch -p1 < "$proof/dompurify.patch" &&
    patch -p1 < "$proof/yaml.patch" &&
    npm ci --ignore-scripts --no-audit --no-fund --cache "$scratch/npm-cache")
  (cd "$build" && node rebuild.cjs && node rebuild-other.cjs core)
  python3 "$proof/verify.py" "$build" dompurify.tgz js-yaml.tgz
done
cmp first/rebuilt/swagger-ui-bundle.js second/rebuilt/swagger-ui-bundle.js
cmp first/rebuilt/swagger-ui-bundle.js.LICENSE.txt second/rebuilt/swagger-ui-bundle.js.LICENSE.txt
cmp first/rebuilt-core/swagger-ui.js second/rebuilt-core/swagger-ui.js
```

The [receipt](build-receipt.json) binds the two builds to the dependency archives, emitted input inventory, JS and generated notices. The verifier reads the webpack stats for every emitted source file and compares its path and digest with the historical tarball-verified inventory. It checks both replacement modules against their pinned tarballs and verifies the root and installed locks. Both independent builds had the same 1,930 bundle module records, with two changes among 1,514 third-party inputs across 113 emitted npm package instances compared with upstream. Only `dist/js-yaml.mjs` changed since the sanitizer rebuild. The generated license text changes the version in the DOMPurify attribution.

The unpatched control used the same staging and build commands with the original manifest and lock. Its bundle and legacy core matched the official reference files in the staging helper's `original-dist.zip`.
