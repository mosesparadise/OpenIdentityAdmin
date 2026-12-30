# Check the custody of restricted evidence

[Release trust](provenance.md) · [Retention decisions](retention.md) · [Private submission](../079-assurance-evidence/handoff.md) · FR-12/25 · NFR-08/10/11

Use the [offline verifier](../../scripts/assurance/custody.py) on a frozen, dedicated review copy. It reconciles the expected files with the custody register, checks recorded access against grants and checks existing disposal receipts against their schedules. Keep originals and independently authenticated decisions under separate administration. No command here transfers files, grants access, signs, submits or deletes.

## Establish the inventory

1. Assign a records owner, evidence custodian and independent reviewer. Before collection register the expected revision, configuration, sources, artifacts, capture windows, recipients, purpose and retention basis, including missing and failed observations. Keep identities behind opaque references. Record immutable object versions and digests. Verify signatures, time sources and completeness independently.
2. Minimize material before capture. Exclude credentials, key material, raw account data and unnecessary browser output. Store permitted records encrypted in approved locations. Separate key management, storage administration, access approval and audit custody. Log reads, grants, denials, copies, handovers and revocations to independently retained history. Reconcile access policy, actual permissions and exceptional access. Confirm receipt before releasing prior custody.
3. Reconcile the inventory with the original plan, access logs, approvals, holds and all copies. Record non-file references by SHA-256 of their independently retained source documents. Authenticate the completed inventory's SHA-256 through a separate trusted channel. Do not derive the expected pin from the folder during verification. Recheck the pin after any change.
4. Prepare a private Linux directory outside the checkout under trusted parents with an exclusive operator account. Restrict the directory to its owner (0700) and regular files to that owner (0600 or 0400). Freeze concurrent writers and access changes. Use a dedicated read-only snapshot where possible. Place only `custody.json` and the retained `<id>.evidence` files there. Do not copy disposed content back for this check.

## Record format

See the [synthetic controls](../../scripts/test_assurance_custody.py) for an example. Use exact fields, opaque identifiers and UTC calendar dates as in [retention](retention.md). Use lowercase SHA-256 for all digest fields. Store one record per unique payload in this inventory. Track replicas and transfers separately and cover all authorized copies in the decision evidence.

| Structure | Required content |
| --- | --- |
| `custody.json` | `schema` integer 1, `revision` (40 lowercase hex), `configuration` digest, `observed` today and `items` keyed by opaque ID. Maximum 1 MiB and 128 items per inventory. Reconcile multiple inventory pins independently. |
| Item | `sha256` of original bytes, `captured` date, `initial` and final `custodian` identifiers, `log` digest of the reviewed access log, `grants`, `events`, `schedule` and `disposal`. Each retained payload is nonempty and at most 256 MiB. |
| `grants` | Object keyed by grant ID. Each value has `kind` (`read` or `transfer`), authorized `actor`, inclusive `start`, exclusive `until` and `approval` digest. Represent early revocation in the actual end bound. |
| `events` | Ordered list of successful reads and transfers with `kind`, incumbent `custodian`, `actor`, `date`, `grant` ID and unique `receipt` digest. A transfer makes the actor the next custodian. Verify same-day ordering, actual grant times, signers and denied attempts against original evidence. |
| `schedule` | The exact [cohort fields](retention.md#private-record-and-command) for this item. Preserve the original trigger, including event dates before capture. Creating a review copy must never restart the retention period. For a retained item record today's decision. For a disposed item preserve the policy, dependency clearance, hold history and expiry decision as of disposal. |
| `disposal` | Null for retained items. Otherwise provide `date`, `authority` (schedule owner), `authorized` date, `approval` digest, `operator` (final custodian), separate `witness` and unique `receipt` digest. No modeled grant may extend beyond disposal. |

Keep receipt digests separate from all approval digests. Require schedule acceptance and a valid review window, expiry of the period, cleared dependencies, release of every hold and independent disposal authority before destruction. Review exact times again immediately before action. A modeled `review` outcome alone never suffices. Record method, scope, witness, complete copy reconciliation, exceptions and verification, including replicas, caches and backups. Track deferred disposal until confirmed. Preserve the receipt under its own schedule. A recovered disposed file requires immediate isolation and [incident review](../../docs/operations/identity-incident.md).

## Verify and interpret

```sh
python3 scripts/test_assurance_custody.py
python3 -m scripts.assurance.custody "$folder" "$revision" "$configuration_sha256" "$inventory_sha256"
```

Exit 1 rejects missing, changed, unlisted, linked or inappropriately accessible files, broken custody, invalid receipts and other inconsistent inputs. Preserve the evidence, restrict access and investigate. Exit 2 identifies unresolved retention decisions for retained items. Exit 0 confirms only the modeled checks. Active holds and dependencies still protect records. All outputs with counts omit file names, actors and digests. Keep even aggregate results private.

The checker cannot establish authenticity, complete collection, content safety, live permissions, physical destruction or absence elsewhere. Follow up on any missing source, grant, clock interval or copy. Independently test storage encryption, immutability, restore exclusions and access denial before operational use.
