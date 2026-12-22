# Private Scalar build

The BFF restores IdentityPlatform.Vendor.Scalar from this directory's feed. The assembly keeps the Scalar.AspNetCore name. Its embedded script includes parse5 8.1.1 and entities 9.0.0. Both HTML consumers in the Markdown renderer use the fixed parser. The [selection](../activation-review-2026-12-22.json) links the assembly, HTTP resources, licenses and advisory evidence.

## Reproduce the reviewed bytes

Use a disposable Linux x64 directory, CPython 3.12.14 with zlib 1.3.2 and PyYAML, Node 24.19.0, pnpm 11.19.0 and .NET SDK 10.0.405. Python and zlib versions matter for gzip bytes. From the repository root run the following commands.

```sh
scratch=$(mktemp -d)
python3 eng/contracts/vendor/scalar177-reproduction/rebuild.py "$scratch/source"
python3 eng/contracts/vendor/scalar-wrapper/build.py "$scratch/source"
```

The first command verifies release inputs and compares the standalone script, source map and normalized module graph to the original release evidence. The second command consumes that fresh workspace once. It verifies the original outputs, replaces both parser links with hash-pinned npm inputs and runs the standalone build. It compares the changed sources to their npm bytes and checks the complete multiset of unaffected mapped sources. Vite warns about the upstream Tailwind transform. The module graph and generated bundle checks complement the source map comparison.

The pack step extracts the middleware, shared C# sources, license, favicon and initialization script from the pinned Scalar source archive. Only the pinned enum generator is restored in a temporary build directory. Its NuGet cache and build outputs stay outside the package. The script normalizes ZIP metadata and compares the fixed source map digest, module graph and complete package with the reviewed evidence. Repeat both commands in a new directory for an independent replay.

For cached inputs pass the same source archive to both commands using `--source`. The replay accepts `--archives`, `--api-archive` and `--store-dir`. Offline builds also require the hash-named parser, decoder and generator archives in the workspace's `.rebuild-inputs` directory. For a new candidate only, `--output` on the second command writes a package and graph to a separate directory. Review the new hashes, mapped content, licenses, advisories, package identity and served assets before selection.
