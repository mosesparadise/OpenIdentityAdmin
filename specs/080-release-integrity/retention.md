# Review schedules and held records

[Data inventory](data-flows.md) · [Privacy review](../../docs/operations/privacy-review.md) · [NFR-10](../../docs/approved-v0.2/00-prd.md) · FR-05/12/25 · NFR-08/11

Use the [checker](../../scripts/assurance/retention.py) on a frozen, privately reviewed daily inventory. The unit is a cohort with the same owner, policy, trigger day, dependency and set of holds. Split differing cases, including copies across systems or jurisdictions. Review even small and expired cohorts. The checker has no application connections or disposal mode.

## Start from the proposals

| Class | Proposed days | Trigger in UTC | Review with |
| --- | ---: | --- | --- |
| `platform`, `browser`, `ticket` individually | 365 | Audit event occurrence in the respective journal | DATA, security and the delivery custodian |
| `logs` | 30 | Operational entry occurrence | OPS, telemetry and hosting owners |
| `ended-sessions` | 30 | Recorded end of a local session | AUTH and session owner |
| `other` | No default | Document each separately, such as the capture date of a backup | Relevant controller, records and system owners |

Treat all periods as proposals until the deployment owner and appropriate privacy or legal reviewers decide. Record purpose, applicable rules, minimum and maximum periods, exceptions, start event, exact clock semantics, responsible owner, copies and approved procedure in the basis. For other periods or deviations require a rationale. Do not apply session cleanup to active access, grant history, tombstones or audit evidence. Track untriggered, missing and indefinite cases with owners outside the finite model. An absent trigger is never proof of expiry. Resolve conflicts between mandated preservation and maximum retention with legal review immediately.

Reconcile cohorts to each system, including mail queues, external recipients, backups, recovery copies, audit projections, incident files and evidence. Require independent review of completeness, actual field use, job settings, date sources and applicable holds. Never fabricate a cohort for an empty class. Document an empty class separately and keep the automated review incomplete. Pin the exact reviewed inventory digest outside its storage boundary. Replace the pin and record after every change, including a new hold. Preserve decision history separately.

## Private record and command

Use the [test fixture](../../scripts/test_assurance_retention.py) as a synthetic example. Run `python3 scripts/test_assurance_retention.py` in the checkout. For a real review use an operator-owned private Linux directory outside the checkout, a single-owner regular JSON file up to 1 MiB and independently trusted inputs. Pass only paths and non-secret digests. Keep output restricted.

```sh
python3 -m scripts.assurance.retention "$daily_file" "$revision" "$configuration_sha256" "$inventory_sha256"
```

Provide precisely these fields. All dates use `YYYY-MM-DD`. Use lowercase hex for digests and revision. Use short opaque references matching `[a-z0-9][a-z0-9_.-]{0,95}` for identities. Keep identifying details in the source record.

- Root fields are `schema` (integer 1), `revision` (40 hex), `configuration` (SHA-256), `observed` (current UTC day) and `cohorts` keyed by distinct opaque IDs. Cover every proposed class. Additional classes use `other`.
- Each cohort supplies `class`, `owner`, `days` (integer 1–36,500), `basis` (SHA-256), `decision`, `trigger`, `holds`, `dependency` and `expiry`. A pending decision is null. Otherwise supply `reviewer` distinct from owner, `date`, next `review`, `outcome` (`accepted`, `conditional` or `rejected`) and `evidence` (decision digest). Verify real authority and document contents independently.
- Give `holds` as a list, empty only after checking for holds. Record `id`, issuing `authority`, date `issued`, next `review` and `release`. Release is null until documented by the issuing authority, then contains `authority`, `date` and `evidence` (digest). A shared hold must agree across all affected cohorts. Sign-off on one hold cannot clear another. Recheck the complete authoritative hold inventory immediately before any subsequent action.
- Set `dependency` to `unknown`, `linked` or `clear`. Check audit links, deliveries, live bindings, pending work, incidents and restore paths. Treat incomplete evidence as unknown. The [audit planner](../../docs/operations/audit-retention.md) inspects at most 128 old events per journal. Its sample cannot establish clearance across a store or external copies.

## Recompute the decision

In order, set `expiry` to `hold` for any unreleased hold, `preserve` for unresolved or linked dependencies, `review` if the trigger day is strictly earlier than the current UTC day minus the period, otherwise `retain`. The cutoff day itself stays in scope for retention. This conservative day-level screen can differ from the journal planner's second-level comparison. Use authoritative instants and earlier alerts for precise deadlines. An expired review never lifts a hold.

Exit 1 means unavailable, stale, inconsistent or invalid inputs. Exit 2 reports pending, conditional or rejected policy, due reviews, unknown dependencies or unprotected cohorts past the modeled period. A scheduled review is due on its date. Exit 0 means the supplied inventory has no such blockers. Held and linked records still require preservation. `past_period` includes protected cohorts. `custom` counts departures and `other`. Count a due hold once across cohorts. Counts cover cohorts and review issues, never the number of individuals. Reconcile missing sources, duplicate coverage, evidence, statutory limits and permissions separately. **No result authorizes release or deletion.**

For ordinary account closures and older backups, follow the [deletion recovery drill](../../docs/operations/deletion-recovery.md).
