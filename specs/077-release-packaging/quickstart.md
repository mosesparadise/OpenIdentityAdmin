# Prepare a release candidate

Use a trusted, reviewed checkout on Linux with glibc and Python 3.12, the repository .NET SDK and configured package feeds. Use a private build worker without deployment credentials. Keep the destination parent private. The output name must be new.

```bash
python3 scripts/test_release.py
umask 077
work=$(mktemp -d)
python3 scripts/product_release/publish.py "$work/hosts"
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
