# Product release build definition

[Release procedure](quickstart.md) · [Packaging](../077-release-packaging/quickstart.md) · [Engineering evidence](verification.md)

This build type describes `scripts/prepare_release.py` on a trusted Linux AMD64 worker with local Docker. Its external input is one exact Git revision. The script uses a clean checkout, pinned runtime base and locked restore to publish five framework-dependent hosts. It builds and checks the local image set and rehearses both provider profiles. The output path is a new private directory chosen by the operator. Paths and credentials are excluded from the statement.

## Statement

Preparation creates `product.provenance.json` using [in-toto Statement v1](https://github.com/in-toto/attestation/blob/main/spec/v1/statement.md) with the [SLSA provenance v1 predicate](https://slsa.dev/provenance/v1). The builder URI identifies the procedure. Use the revision in the statement when inspecting the code. Tool versions are builder declarations. The checks require the same .NET SDK, Docker engine, Buildx, Python and tracked builder inputs at the start and end. Use an isolated worker and a fresh checkout. Endpoint checks cannot establish what happened between them or exclude ignored files, a compromised tool or a compromised builder.

The subjects are the release manifest (logical name `hosts/release.json`), the five Docker configuration digests, the six inventory and receipt files and the CycloneDX bill. The release manifest binds every host file. Docker configuration digests identify local images. Publishing registry images would require separate evidence.

The resolved dependencies identify the Git commit, selected source files, lock files, local wrapper archives and base and rehearsal image digests. The logical `build-inputs.json` digest covers the sorted map of relative POSIX paths to SHA-256 of file contents across `BUILD_INPUTS` in [the producer](../../scripts/product_release/provenance.py). This map is reconstructed from the commit. The canonical JSON representation uses sorted keys, ASCII escapes, compact separators and one trailing line feed. The managed and JavaScript reports carry the package-level hashes. The exercise images are verification inputs only.

## Independent comparison

Run `python3 scripts/test_release_provenance.py`. Keep the revision, release digest and provenance digest from the original build record under separate custody. With that trusted checkout and the original private artifacts, supply those three values independently. Set `CANDIDATE` to the five-host directory.

```sh
PYTHONPATH=scripts python3 - <<'PY'
import os
from pathlib import Path
from product_release import provenance
provenance.verify(Path(os.environ['CANDIDATE']), os.environ['REVISION'],
                  os.environ['RELEASE_SHA256'], os.environ['PROVENANCE_SHA256'])
print('Release contents, build inputs and statement match')
PY
```

This comparison reconstructs the statement and checks original file contents. The digest must come from a trusted record kept separately. The statement alone cannot authenticate a worker, demonstrate a SLSA assurance level or authorize a release.
