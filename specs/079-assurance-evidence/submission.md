# Restricted submission inventory

This is a private working record for release engineering and the authorized representative. Keep the original evidence, identifiers, identities, approvals and correspondence in controlled storage. The [approved workflow](../../docs/approved-v0.2/09-security-certification.md) separates engineering preparation from signing, payment, submission, publication and any use of a certification mark.

## Prepare the record

Use a trusted Linux host and a private directory outside the checkout, as in the [candidate procedure](candidate.md). Start with a new file. The following commands refuse to overwrite an existing inventory.

```sh
(
  set -euC
  umask 077
  python3 -m scripts.assurance.submission --template > "${PRIVATE_FOLDER:?}/submission.json"
)
```

Fill in the trusted candidate `revision` and `configuration` from the release record. Keep `schema` at 1. Use null for missing work. Never infer a pass from an empty field. Check these records again after changes to authentication, protocol handling, claims, consent, keys, clients, deployment routing or dependencies.

| Record | Evidence and owner action |
| --- | --- |
| `basic` | Leave null. [A-001](../../docs/amendments/A-001-certification-sequencing.md) blocks Basic OP under the pinned suite. Reconsider only with evidence of supported S256 throughout the plan and the required authorization. Keep administrator PAR. |
| `config` | Leave null until the two-provider fixture evidence is available. Then include exactly `PostgreSql` and `SqlServer`. Each value is null for a missing export or an object with `planId`, `testId` and `sha256` for the protected original. Use the exact identifiers from the corresponding receipt. |
| `findings` | Use null or the digest of the [private register](private-review.md) saved as `findings.json`. The checker compares the original bytes and checks the risk record against this candidate. When present, `support.independent_assessment` must reference the report digest in the register. |
| `support` | Keep every template key. Provide null or a private reference with `owner` (opaque identifier), `recorded` (UTC date YYYY-MM-DD) and `sha256` (64 lowercase hex characters). A reference can describe an open decision. |

Keep the [paired evidence](candidate.md) in the same directory as the inventory. If the custodian has authorized original exports, save them unchanged as `PostgreSql.export` and `SqlServer.export`. The reader hashes each private regular file up to 256 MiB without parsing, extracting or uploading it. Never invoke a publishing or package-creation endpoint to populate the inventory. Match each original to the declared plan, test, provider, deployment and candidate independently. Inspect the contents, origin and any signatures under the authorized procedure. Replacing an export and changing its declared digest together can evade a byte comparison.

## Human review

- Security owners review all applicable ASVS levels, exclusions, independent assessment scope, severity, corrections and retests. Record unresolved threats and residual risks. Reconcile any warnings, missing conditions, skipped requirements and manual checks for each provider.
- Engineering and deployment owners reconcile configuration, package and source provenance, trust and routing, and security regressions. Include flows outside these profiles such as device flow, PAR, administration, recovery and BFF sessions. Preserve the originals behind each reference and verify them separately.
- Use only disposable test identities, clients and keys. Before any authorized publication, deactivate the test clients and revoke their credentials. Record separate `client_deactivation` and `credential_revocation` evidence. Inspect exports for private material and follow the current Foundation retention and disclosure rules.
- The authorized representative resolves how both providers are represented, confirms current rules, signatory, declaration, fee or waiver and submission status. Record Foundation listing and mark authorization separately. The summary lists missing submission status, listing and mark records under `external_records_missing` so later decisions stay separate from preparation work. Do not make external contact or incur fees through this procedure.

## Inspect the gaps

```sh
python3 -m scripts.assurance.submission "$PRIVATE_FOLDER" "$EXPECTED_COMMIT" "$EXPECTED_CONFIGURATION_SHA256"
```

Exit 1 indicates invalid, mismatched or unavailable declared evidence. Exit 2 reports outstanding decisions. A valid inventory under A-001 always returns 2. Config OP can be `absent`, `incomplete` or `awaiting_review`. Even paired exports leave attribution and condition review open. The summary identifies missing references, counts informational entries and reports residual finding counts without identifiers. No inventory field or CLI option authorizes release, submission, payment, publication or a certification claim.
