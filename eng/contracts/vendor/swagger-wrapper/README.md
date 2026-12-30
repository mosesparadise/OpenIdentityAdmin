# Project-local Swagger UI package

The Admin BFF consumes `IdentityPlatform.Vendor.SwaggerUI` 11.0.1-identityplatform.2 from the repository feed. Its net10.0 assembly retains the Swashbuckle middleware, namespace and resource names used by the protected Swagger routes. The package contains all 15 SwaggerUI C# files from Swashbuckle 11.0.1 and its shared embedded resource provider, compiled against the ASP.NET Core shared framework. The package carries the two upstream index templates and two compressed web assets. The BFF supplies its protected index and serves the JavaScript bundle and stylesheet. The bundle pins DOMPurify 3.5.1 and js-yaml 4.3.3. The sibling Scalar package remains independently pinned.

The build verifies each selected source file from the upstream commit against `sources.json`, including the upstream signing file. File hashes use LF for text. The index resources use upstream Windows release line endings. The stylesheet receives the upstream source-map removal. The webpack bundle and generated license have independent SHA-256 pins. See the [Swagger build and inventory](../swagger5341-dompurify351/README.md) and the [pinned Swashbuckle sources](https://github.com/domaindrivendev/Swashbuckle.AspNetCore/tree/5e0111cb0742acd1fea0cbbf32d2aa5e8b67a3cb).

## Reproduce the package

Use Linux with .NET SDK 10.0.404, Python 3.12.14 and zlib 1.3.2 for byte comparison. Follow the [JavaScript rebuild](../swagger5341-dompurify351/README.md) first. From the repository root, set `SWAGGER_BUILD` to the resulting build directory containing `rebuilt/swagger-ui-bundle.js`. Run the following commands with a new scratch directory.

```sh
scratch=$(mktemp -d)
curl -fL https://api.github.com/repos/domaindrivendev/Swashbuckle.AspNetCore/tarball/5e0111cb0742acd1fea0cbbf32d2aa5e8b67a3cb -o "$scratch/swashbuckle.tgz"
curl -fL https://registry.npmjs.org/swagger-ui-dist/-/swagger-ui-dist-5.34.1.tgz -o "$scratch/swagger-dist.tgz"
python3 eng/contracts/vendor/swagger-wrapper/rebuild.py \
  --source "$scratch/swashbuckle.tgz" --dist "$scratch/swagger-dist.tgz" \
  --bundle "$SWAGGER_BUILD/rebuilt/swagger-ui-bundle.js"
```

The command compiles in a fresh temporary directory, builds with the SDK's NuGet pack task, normalizes ZIP metadata, then compares the complete package with the checked-in feed. Two clean builds produced package SHA-256 `66212b15189b3b7bcd4483be3b5ab986d5414eaae6fe80c242838c055369d701`. Use `--output <directory>` to retain an independent copy.

For future upgrades, change the private package version when any shipped byte changes. Advance the fixed ZIP entry timestamp with each revision. MSBuild can reuse the old DLL if both size and modification time match. Update the source and JavaScript pins, the feed, central package reference and affected locks together. The root NuGet configuration maps this exact private package ID to the repository feed. Ordinary builds need only the checked-in package.
