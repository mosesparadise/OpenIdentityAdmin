# Compare a restored audit journal with independent evidence

Use this procedure to check **one frozen snapshot**. A journal entry and its handoff file can be changed together and still pass [local verification](audit-integrity.md). Compare the restored copy with a record signed and retained before the suspected change. A match covers the acknowledged receipts and published projections in that snapshot. It cannot establish the accuracy of the original events or the completeness of a compromised initial capture.

## Separate custody

| Role | Responsibility |
| --- | --- |
| Backup operator | Produce consistent database and volume copies. Record the protected deployment, provider, store, copy references, capture time in UTC and Migrator version. Keep sources read-only. |
| Evidence custodian | Maintain a separate append-only inventory and signing key outside the application, database, backup and spool administrators' control. Assign each capture a fresh nonzero snapshot UUID. Keep each journal's original line and detached signature in independently controlled immutable storage. |
| Investigator | Obtain the expected snapshot, deployment, journal, approved key fingerprint and key validity history from the trusted inventory. Use a trusted verifier and a separately authenticated copy of the public key. |

Inventory each expected capture window **before** collecting evidence. Track Platform, Browser and Ticket individually. Link the inventory sequence, snapshot UUID, backup references, receipt counts, completion status, timestamp and key version. Reconcile expected and received items. A signature alone cannot detect a missing capture or replay of an entire older inventory. Never choose the expected UUID or trusted key from the material being investigated.

## Capture a candidate

1. Follow [store and directory preparation](audit-integrity.md#prepare-a-consistent-view) on trusted Linux. Use a read-only database identity restricted to one store and a read-only private directory. Export `Database__Provider`, the selected connection and `AuditIntegrity__Directory` through protected configuration. Keep paths, connection strings and evidence out of logs. Use the same database engine and build for comparison.
2. Work in a fresh private staging directory outside the spool. Set `AuditEvidence__Snapshot` to the assigned UUID. Leave `AuditIntegrity__Page`, `AuditEvidence__Record`, `AuditEvidence__Signature` and `AuditEvidence__PublicKey` unset. Do not enable role provisioning. Always select the operation explicitly.
3. Capture one journal per invocation from a stable database and file set. Never redirect onto an archived original. This example assumes Bash and a published Migrator at `$MIGRATOR`.

```bash
umask 077
set -o noclobber
dotnet "$MIGRATOR" --Operation capture-audit-evidence --AuditIntegrity:Journal Platform > platform.candidate
```

Check the exit code before using stdout. Only exit 0 from capture produces a candidate. On failure quarantine any output. For Browser or Ticket, change the journal, connection, directory and output filename. The custodian should independently reproduce the candidate on the identified copies, check the expected format, identity and count, and compare the exact bytes before signing. The capture process has no authority to certify its own output.

## Sign outside the application

The signed message is one ASCII line ending with exactly one LF. The layout is `audit-evidence-v1|snapshot|provider|journal|count|digest`. The snapshot is a lowercase hyphenated UUID. Provider and journal names match the [operator settings](audit-integrity.md). Count is a positive invariant decimal. The digest is uppercase hexadecimal SHA-256 of the following concatenation, in the provider's native ascending event UUID order.

For each completed receipt with no due time, append the ASCII prefix `eventId|revision|attempts|deliveredAt|length:` followed immediately by the exact verified version-one file bytes. UUIDs use the same lowercase form. Numbers use invariant decimal, including the stored delivery timestamp and byte length. There are no extra separators. The record excludes event IDs, source values and filenames. Restrict it as operational evidence.

Use ECDSA P-256 with SHA-256 and a DER-encoded signature. The verifier takes a base64 DER SubjectPublicKeyInfo public key. Sign the unmodified line including LF. The following commands demonstrate interoperability **only in a disposable offline custody workspace**. Never supply the signing key to the Migrator. Production key generation, storage and access require separate controls.

```bash
umask 077
openssl genpkey -algorithm EC -pkeyopt ec_paramgen_curve:P-256 -out drill.pem
openssl pkey -in drill.pem -pubout -outform DER -out drill.spki
openssl dgst -sha256 -sign drill.pem -out platform.sig platform.candidate
openssl dgst -sha256 drill.spki
```

Record the public key fingerprint through the independent trust channel. Retain the exact candidate as `platform.record` and its signature together with the inventory entry. Protect signing material separately. Do not upload drill keys or evidence to source control, CI logs or chat.

## Verify a restored copy

Use the approved snapshot UUID from the inventory and the same journal and provider. Check the pinned public key fingerprint first. Recover the line and signature into a private read-only location. The example validates the original file and final LF before passing the line through the environment. Run it with shell tracing disabled.

```bash
set -eu
test "$(wc -c < platform.record)" -le 257
test "$(wc -c < platform.sig)" -le 128
test "$(wc -c < trusted.spki)" -le 128
IFS= read -r AuditEvidence__Record < platform.record
printf '%s\n' "$AuditEvidence__Record" | cmp -s - platform.record
export AuditEvidence__Record
AuditEvidence__Signature=$(openssl base64 -A -in platform.sig)
AuditEvidence__PublicKey=$(openssl base64 -A -in trusted.spki)
export AuditEvidence__Signature AuditEvidence__PublicKey
dotnet "$MIGRATOR" --Operation verify-audit-evidence --AuditIntegrity:Journal Platform
```

Start with a clean environment for each operation. Configuration values for the record, signature and key are each limited to 256 characters. The verifier reconstructs the signed LF and authenticates the submitted line before database inspection. It compares the whole recomputed line, including the requested snapshot, provider and journal.

| Exit | Action |
| --- | --- |
| 0 | Capture produced an unsigned candidate, or verification printed `Audit evidence matches.` Check which command ran and reconcile the inventory. |
| 1 | No conclusion. Check readiness, access, copy stability, filesystem support and the deadline. |
| 2 | Invalid configuration or untrusted proof. Check missing inputs, signature, pinned key, curve, format and operation. Do not substitute a key from the archive. |
| 3 | A local file or source failed verification. Preserve the aggregate page report and use the [finding procedure](audit-integrity.md#investigate-findings). |
| 5 | Empty journal. Record and investigate an unexpected absence. No positive evidence was produced. |
| 6 | Capacity exceeded. Record incomplete coverage and escalate. |
| 7 | The supplied signature verified but the independent line differs. Check copy identity, journal, provider and version before investigating coordinated changes. |

Each command inspects up to 1,048,576 completed receipts, in batches of 128 with one lookahead and a cooperative 15-minute deadline. It restarts from the beginning on a new invocation. There is no partial signature or resume token. Blocking storage calls may outlast cancellation. The database and filesystem do not share an atomic snapshot. Concurrent writes invalidate the exercise even if the command completes.

## Gaps, recovery and rotation

- Preserve both copies, the original record and inventory. Record gaps, late or duplicate captures, unavailable keys and unexplained empty journals as unresolved. Alert the investigation owner. Never overwrite a baseline, backdate a replacement or clear a receipt. Recheck a trusted restore separately.
- At rotation, independently validate and register the new key fingerprint, approvers and UTC cutover. Sign a fresh capture under the new key. Retain historical public keys and their authorized intervals. Verify each prior record with the key approved for its original window. A suspected compromise requires incident review of the affected interval and independent corroboration before trust resumes.
- Pending or unacknowledged events, changes to unpublished fields, extra files, downstream copies, events after capture and changes made before the first trusted snapshot are outside this comparison. Use [queue diagnostics](queue-diagnostics.md) and separate downstream reconciliation.
- Before deployment, obtain owner and security approval for trusted operators, key management, isolation, consistent backup boundaries, cadence, capacity and incident handling. Privacy and legal owners determine jurisdiction, access, retention, dependencies, destruction and holds. This drill enables no production forwarding, scheduled collection or deletion.
