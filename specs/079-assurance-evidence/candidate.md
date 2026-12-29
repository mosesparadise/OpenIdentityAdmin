# Reconcile two Config OP fixture executions

Follow the [private runner procedure](../../docs/operations/config-op.md) and [evidence custody rules](private-review.md). Use an isolated trusted host. Keep raw data out of the checkout, shared terminals, chat and public CI. The CLI accepts only regular owner-private files outside the repository, with one link and at most 1 MiB each. Use a private parent directory, an owner-only umask and separate storage for protected originals.

## Before the run

Record the expected revision and configuration independently. Use exact UTF-8 JSON files without extra fields, duplicate keys or non-integer numbers. Calculate each SHA-256 over the original file bytes, including any final newline. Use lowercase hex for commits and digests. Have the deployment owner prepare the following three records before starting the suite.

1. Prepare `PostgreSql.deployment.json` and `SqlServer.deployment.json`. Each has a `provider` matching the filename stem, `revision` (40-digit commit), `version` (issuer), `dotnet` (runtime), `openiddict` (server package), `clients` (digest of the common synthetic client settings), `manifest` (digest of that deployment manifest) and `tls` (digest of its trust, routing and certificate evidence). Use string values and three numeric version components without build metadata. This format only handles stable versions.
2. Prepare `profile.json` with integer `schema` 1. Repeat `revision`, `version`, `dotnet`, `openiddict` and `clients` from both deployment records. Use these exact product settings.

| Field | JSON value |
| --- | --- |
| pkce | `["S256"]` |
| administratorPar | `true` |
| responseType | `"code"` |
| responseMode | `"query"` |
| registration | `"static_client"` |

3. In the same profile set `deployments` to an object with exactly `PostgreSql` and `SqlServer` mapped to the respective deployment record digests. Record the SHA-256 of the resulting profile as `EXPECTED_CONFIGURATION_SHA256` in the trusted release record. Give the runner that digest. Review the client settings, TLS evidence and actual manifests against the three declared digests for each store. The checker verifies the profile and deployment record bytes. Custodians must verify the underlying originals and how the fixtures correspond to the intended release.

## After the run

Place the three records beside the six runner outputs. Keep the exact captured responses. Fetching a new export can change the order of events with equal timestamps. Do not replace or edit the original files.

```sh
python3 scripts/test_assurance_candidate.py
python3 -m scripts.assurance.candidate "$CONFIG_OP_OUTPUT_DIRECTORY" "$EXPECTED_COMMIT" "$EXPECTED_CONFIGURATION_SHA256"
```

The version 2 receipt binds the configuration and the exact terminal `<provider>.info.json` and `<provider>.log.json` bytes through the provider receipt digests in `discovery.trx`. Inspect the native marker for each store. The three versions come from the issuer's informational version, the running .NET environment and the loaded OpenIddict Server assembly. The checker compares the profile with these versions, rechecks both provider rows, pinned plan and module identities, suite, variant, issuer and minimum condition set. A pre-version-2 receipt requires another authorized run.

Exit 1 indicates invalid or missing evidence. Exit 2 flags informational entries for manual review. Exit 0 indicates agreement on the mechanical checks. In every case, review all conditions against the original exports, omitted branches, production differences, administrative PAR enforcement, clients, report authenticity and provenance. Retain original signed exports separately. A fixture comparison cannot establish the declared production configuration, a successful Basic OP run, completed independent assessment or certification.
