# Vulnerability response evidence

[Release criteria](../../docs/approved-v0.2/09-security-certification.md) · [Independent review](../079-assurance-evidence/private-review.md) · [Verification](verification.md)

Use this private check for reported vulnerabilities, dependency alerts and assessment follow-up. The source register and underlying evidence stay with authorized custodians. Reconcile all intake channels and disclose any coverage gaps separately. This checker cannot establish that the register is complete, an individual's independence is real or an exploitability judgment is correct.

## Run a reconciliation

Run `python3 scripts/test_assurance_response.py` for synthetic cases. Store `intake.json` and `response.json` as owner-only, single-link files outside the checkout in the same private Linux directory. Use 0700 for the directory and 0600 for files. Each file is limited to 1 MiB. Use UTC dates in YYYY-MM-DD form. Use lowercase opaque identifiers up to 96 characters, beginning with a letter or digit. Use only letters, digits, dots, underscores and hyphens. Do not include contact details, attack instructions, secrets, tokens or raw report text.

```sh
python3 -m scripts.assurance.response "$PRIVATE_DIR" "$REVISION" "$CONFIGURATION_SHA256" "$INTAKE_SHA256"
```

Supply the current 40-character Git revision, approved configuration digest and independently retained SHA-256 of the original intake file. Keep the intake and all prior snapshots immutable. Use new authorized snapshots for added cases, reassignment, escalation or corrected scope. Reconcile them against the prior snapshot to detect disappearing cases or changed clocks. Keep private approval and change history with the originals.

## File contract

| Location | Exact content |
| --- | --- |
| `intake.json` | Integer `schema` 1, integer `count` and array `cases` of exactly that size |
| Each intake case | Unique `id`, original `revision` and `configuration`, `source`, `component`, report digest `evidence`, `received`, `severity`, `owner`, `triageDue` and `due` |
| `response.json` | Integer `schema` 1, current `revision` and `configuration`, original digest `intake` and object `cases` keyed by the exact intake IDs |
| Each response case | `triage`, `correction` and `retest`. Keep each null until that step is recorded. |
| Triage | `revision`, `configuration`, `reviewed`, `reviewer`, `outcome`, a separate `evidence` digest and `recheck` |
| Correction | Opaque change `reference`, `applied` date and nonempty array `implementers` of distinct identifiers |
| Retest | Current `revision` and `configuration`, independent `reviewer`, `tested` date, a separate `evidence` digest and `result` of `passed` or `failed` |

Use `dependency`, `internal`, `external`, `assessment` or `incident` as the source. Severity is `critical`, `high`, `medium`, `low` or `informational`. Map scanner labels to the approved internal severity in the intake record, preserving the source rating and rationale privately. The authorized response owner sets deadlines at intake. The checker imposes no organizational service levels. Track urgent or sub-day deadlines separately in the incident system.

Record `affected` or `unknown` against the original candidate with null `recheck`. Resolve uncertainty before claiming a correction. A `not-affected` decision needs independent review, a supporting record and a later recheck date. It cannot include a correction or retest. Reopen it on that date or when the candidate changes. Preserve the original disposition when documenting a fresh scope review. A correction needs a passing retest of the current revision and configuration by someone outside the implementers, owner and triage reviewer.

## Read the result

- Exit 1 rejects inaccessible, inconsistent or malformed evidence. No case details are emitted.
- Exit 2 reports blockers. These include missing triage, overdue unresolved findings, expired or stale dispositions, incomplete or failed retests and unresolved critical or high risk. A single case may have multiple blockers.
- Exit 0 means no modeled blocker remains in the supplied register. Review residual risks and owners, missed deadlines and the independent assessment separately. A lower-severity open case may remain before its deadline. The output always sets `release_approval` to false.

Deadlines include their UTC calendar day. A time-limited disposition reopens on its recheck date. Missing the recheck is recorded separately from missing the original due date. A later successful retest preserves earlier deadline misses. Historical records must remain available for review.

The [operating procedure](../../docs/operations/vulnerability-response.md) covers private intake, dependency updates and coordinated disclosure.

The [identity incident rehearsal](../../docs/operations/identity-incident.md) records recovery checks and outstanding notification decisions.
