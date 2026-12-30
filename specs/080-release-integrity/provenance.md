# Product release build definition

[Release procedure](quickstart.md) · [Packaging](../077-release-packaging/quickstart.md) · [Engineering evidence](verification.md)

This build type describes `scripts/prepare_release.py` on a trusted Linux AMD64 worker with local Docker. Its external input is one exact Git revision. The script uses a clean checkout, pinned runtime base and locked restore to publish five framework-dependent hosts. It builds and checks the local image set and rehearses both provider profiles. The output path is a new private directory chosen by the operator. Paths and credentials are excluded from the statement.

## Statement

Preparation creates `product.provenance.json` using [in-toto Statement v1](https://github.com/in-toto/attestation/blob/main/spec/v1/statement.md) with the [SLSA provenance v1 predicate](https://slsa.dev/provenance/v1). The builder URI identifies the procedure. Use the revision in the statement when inspecting the code. Tool versions are builder declarations. The checks require the same .NET SDK, Docker engine, Buildx, Python and tracked builder inputs at the start and end. Use an isolated worker and a fresh checkout. Endpoint checks cannot establish what happened between them or exclude ignored files, a compromised tool or a compromised builder.

The subjects are the release manifest (logical name `hosts/release.json`), the five Docker configuration digests, the seven inventory and receipt files and the CycloneDX bill. The release manifest binds every host file. Docker configuration digests identify local images. Publishing registry images would require separate evidence.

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

## Detached signature

Run `python3 scripts/test_release_signing.py` on Linux with a trusted `/usr/bin/openssl` from OpenSSL 3, an enabled Ed25519 provider and the system OpenSSL configuration. The tests generate disposable keys. Keep rehearsal keys, files and fingerprints out of the production trust store. No production identity or release approval is provided by the repository.

A signing custodian must separately authorize the build, revision, release digest, statement digest, signer and its active period. Obtain `SIGNER_SHA256` from that independent approval. It is the lowercase SHA-256 of the exact public PEM file in canonical `openssl pkey -pubout` format, including the final newline. Verify the signer’s purpose, expiry, revocation and rotation status through the organization's trust record. Never take the fingerprint solely from files supplied with the candidate.

This utility supports a dedicated external Ed25519 PEM key accessible to the authorized signer on an isolated worker. Use an owner-only private mount. Do not export non-exportable credentials or store a key in the repository, publication directory, command line, environment values or CI. If custody policy requires remote signing, use that approved facility to sign the same bytes and use the public verification command below. The local signer has no remote key integration.

Set `CANDIDATE` to the five-host directory in a private workspace. Keep all reports, keys and their parent directories owner-only (0600 and 0700 respectively). Key paths must be separate from the release workspace. Use a trusted build record for the three anchors. On the authorized signing worker only, supply the key file path.

```sh
python3 scripts/sign_release.py sign "$CANDIDATE" "$REVISION" "$RELEASE_SHA256" "$PROVENANCE_SHA256" "$SIGNER_SHA256" "$SIGNING_KEY_PATH"
```

The signer reconstructs the release statement and checks the independently supplied digest against the bytes to sign. OpenSSL signs the complete canonical statement, including its final newline. It verifies the result before writing a new 64-byte `product.provenance.sig` alongside the statement. A previous file is never replaced.

The independent verifier needs the candidate, the authenticated anchors, the statement and related reports, the detached signature and the approved public key only. Run from the trusted checkout.

```sh
python3 scripts/sign_release.py verify "$CANDIDATE" "$REVISION" "$RELEASE_SHA256" "$PROVENANCE_SHA256" "$SIGNER_SHA256" "$PUBLIC_KEY_PATH"
```

A nonzero result stops handoff. Preserve the failed evidence privately, review the authorization and compare with the original publication. A successful check proves consistency and signature validity for the supplied trust inputs. It cannot establish who approved the key or whether it is still authorized.

## Disposable CI rehearsal

`python3 scripts/test_release_rehearsal.py` runs a synthetic publication through separate signing and verification processes. `python3 scripts/rehearse_release.py` runs the full [five-host build and two-provider installation checks](../077-release-packaging/quickstart.md) on a fresh, trusted Linux runner. It requires the same prerequisites plus the signing prerequisites above. Use an isolated temporary filesystem outside the checkout.

The full workflow runs the package contents and embedded asset tests on those exact hosts. Only then does the rehearsal create a disposable signer. It passes the three original publication values directly to the signing and verification commands. It removes the private key directory before independent verification begins. A failed step fails the job. The worker removes its private rehearsal directories on normal exit or a handled exception. Use ephemeral runner teardown after interruptions. Docker images and build caches follow the existing worker lifecycle.

The workflow uploads only the existing advisory and license outputs from the supply-chain job. The private release statement, inventory, bill of materials, detached signature, keys and publication are outside that artifact path. A successful job is evidence of a rehearsal with a disposable key. Obtain fresh independent authorization and evidence for an actual release.
