# Prepare a release candidate

Use a trusted, reviewed checkout on Linux with glibc and Python 3.12, the repository .NET SDK and configured package feeds. Use a private build worker without deployment credentials. Keep the destination parent private. The output name must be new.

```bash
python3 scripts/test_release.py
umask 077
work=$(mktemp -d)
python3 -m scripts.product_release.publish "$work/hosts"
```

This command uses the committed HEAD for build inputs. Local edits, untracked files and existing build directories never enter the source snapshot. Review and commit intended source and asset changes before publishing. The tool restores locked dependencies for each project, publishes in Release mode without a native launcher and checks the entry assembly, dependency manifest and runtime configuration. It checks the BFF viewer notice against the archived notice. Promotion uses an atomic Linux rename that refuses replacement, including a concurrent empty directory. If an operation fails, choose a fresh output name when retrying. Keep build logs private.

| Directory | Process | Function |
| --- | --- | --- |
| issuer | IdentityPlatform.AuthServer | Authorization server and issuer pages |
| api | IdentityPlatform.Admin.Api | Management service |
| bff | IdentityPlatform.Admin.Bff | Administrator browser boundary and embedded UI |
| worker | IdentityPlatform.Worker | Background jobs |
| migrator | IdentityPlatform.Migrator | One-shot schema and explicit operator commands |

These outputs are build candidates only. Never use a development material directory, sample registration or development defaults to activate public services. Package checks do not demonstrate deployment readiness.

## Inspect the runtime payload

Before promotion the publisher checks the .NET runtime versions against Directory.Build.props, each active dependency graph and the corresponding nonempty assemblies. This includes the Unix SQL client, both provider adapters and both migration assemblies in the installer alone. The package check compares settings to the source snapshot, checks the top-level configuration sections and log levels and rejects unexpected file types, links and additional settings files. It does not authenticate arbitrary package bytes.

The checked-in wildcard AllowedHosts is a template value. Supply host restrictions at runtime. The service defaults do not establish trusted proxy configuration.

Run the following from the same source revision. The negative tests mutate temporary copies of the metadata with placeholder binaries. They also check the original files directly.

```bash
python3 scripts/test_release_contents.py "$work/hosts"
```

## Verify embedded assets

The publisher runs an SDK-only [metadata reader](../../scripts/product_release/ReadAssets.cs) against the output assemblies before promotion. It reads the CLI resource directory without loading the candidates. It rejects external, duplicate and out-of-bounds entries. The reported names and hashes must match all 14 BFF resources and 12 issuer resources. These include the seven generated React files, documentation shell, account styles and scripts and this build's seven compiled localization resources.

The publisher also compares both viewer assemblies and all seven encoded resources with the [reviewed renderer inventory](../../eng/contracts/vendor/activation-review-2026-12-22.json). Activation and authenticated HTTP responses have separate contract and browser tests. The [source verification](../../scripts/verify_admin_ui.py) independently checks the generated assets against the UI source.

```bash
python3 scripts/test_release_assets.py "$work/hosts"
```
