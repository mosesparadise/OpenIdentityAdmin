# M09-D engineering handoff

[Roadmap](../../docs/roadmap.md) · [Twenty engineering items](tasks.md) · [Verification history](verification.md) · [Reproduction](quickstart.md)

**Release decision remains open.** The engineering inventory covers all 345 ASVS 5.0.0 controls. The register has 345 pending applicability decisions and 345 unassessed results. No independent assessment or official conformance result was supplied. Under [A-001](../../docs/amendments/A-001-certification-sequencing.md), public general availability requires completed Basic OP and Config OP certification for the declared configuration. Any change to that gate requires separate approval.

## Rehearsal on 29 December 2026

The last executable change passed [PR #352 verification, attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52487407107/attempts/1) at `9259e39493284b129a6e9190d9cc0f44cf86ad41`. All 155 jobs succeeded. The squash `911db67275ddf038f5e72dcfbc6f2765de95d5ef` had the identical tree. The handoff changes documentation only.

- Rechecked 68 selected archives against GitHub's run, revision, creation window, byte lengths and SHA-256 digests. The 58 reports containing the referenced methods had 5,011 passing results. The [comparison](reconciliation.md) again found 219 observations for 75 candidate methods, including 108 reviewed provider cases and 14 repeated provider executions. The discovery method was present and passed once in each provider's managed application Disclosure report. CI leaves the official plan disabled.
- Confirmed the counts for all 17 chapters and 80 sections. Of the 345 procedures, 112 point to candidate regressions, 154 require manual source review and 79 need external scope evidence. These categories describe where to begin review. They give no pass rate.
- Rechecked the 12 RFC section references in the [quickstart](quickstart.md) against the eight RFC Editor publications using the web reader. Direct access from the build environment still returned a proxy refusal. This check covers section titles and topics. Detailed applicability remains with the assessor.
- Ran the [findings](private-review.md#reconcile), [candidate](candidate.md#after-the-run) and [inventory](submission.md#inspect-the-gaps) CLIs with disposable synthetic files. No protected originals were submitted or published. There was no pinned Config OP container or local suite listener. SQL Server's local filesystem startup issue remains recorded under [T017](verification.md). The later CI reports provide both native provider results.

## Reproduce the handoff

Run the local checks from the repository root on Linux. The test commands exercise synthetic fixtures. The inventory commands read the committed evidence. For a private CI comparison authenticate the original reports first, then follow the [TRX procedure](quickstart.md#reconcile-the-inventory-and-observed-results).

```sh
python3 scripts/check_assurance.py
python3 -m scripts.assurance.reviews
python3 -m scripts.assurance.worklist
python3 -m scripts.assurance.traceability
python3 scripts/test_assurance_findings.py
python3 scripts/test_config_op.py
python3 scripts/test_assurance_receipts.py
python3 scripts/test_assurance_candidate.py
```

The table records a separate end-to-end rehearsal of the three linked private CLI procedures. The inputs used the candidate tests’ synthetic paired fixture, a single synthetic high finding and two distinct placeholder exports. After recording both exports, the rehearsal replaced the SQL Server log and repeated both checks. This exercise neither needs nor produces real suite exports.

| Exercise | Observed result |
| --- | --- |
| [Private findings](private-review.md) | An open high finding blocked. Recording a correction without a retest preserved the block. A failed retest also blocked. A subsequent passing retest closed only that synthetic finding. No release approval followed. |
| [Versioned candidate](candidate.md) | Two fixture receipts, one informational entry per store. Exit 2 required review. Replacing the SQL Server condition log with an empty array returned exit 1. |
| [Submission inventory](submission.md) | With no Config OP evidence the state was `absent`. Two matching synthetic export references moved it to `awaiting_review`. Basic OP remained blocked by A-001. The altered log also invalidated the inventory. No export attribution, submission permission or certification was inferred. |

Keep private originals and the identity mapping in protected custody. Reproduce this comparison against each actual candidate and configuration. Revisit the evidence after changes to protocol handling, authentication, claims, consent, keys, clients, proxy routing, dependencies or deployments. Preserve failed attempts alongside subsequent successful attempts.

## Decisions and owners

| Responsible role | Next decision or evidence | What remains open |
| --- | --- | --- |
| Security and delivery leads | Assign the seven [role codes](../../docs/assurance/README.md) to named people. Allocate the 345 rows by control and component. | ENG 77, AUTH 154, API 21, UX 18, DATA 13, OPS 45 and SEC 17. Twelve pilot rows have all reference fields. The remaining 333 need register references. All decisions require evidence. |
| Product and security owners | Decide the [release profile](../../docs/assurance/README.md#releasedesign-dispositions-still-required) and obtain explicit approval for material changes. | Resolve password-change and blocklist coverage, phishing-resistant MFA and recovery, session lifetimes, consent and immediate authorization changes. Reconcile sender constraints, public client refresh protection, PAR across clients, confidential client authentication and hardware key custody with approved scope. |
| Security and protocol owners | Complete the OAuth, OIDC and NIST crosswalks and decide which assurance levels and profiles apply. | The RFC topic checks and ASVS procedures leave these FR-25 reviews open. |
| Deployment and data owners | Supply actual TLS, routing, database isolation, key custody, audit delivery, retention, disposal and privacy evidence. | Demonstrate behavior on both stores and in the intended operational environment. Establish whether conditional technologies are present. Document exclusions for authorized review. |
| Independent assessor | Review the full applicable ASVS baseline, threat model, authenticated administrative roles, protocol abuse and account recovery. | Retest corrections. Resolve exploitable critical and high findings before release. Record accountable owners, due dates, exceptions, expiry and reassessment triggers for residual risk. No AI or CI review satisfies this role. |
| Protocol owner and authorized representative | Resolve [Basic OP compatibility](../../docs/amendments/A-001-certification-sequencing.md) with the Foundation through an authorized process. | The pinned suite omits required PKCE on ordinary Basic OP requests. Preserve S256 and administrator PAR. Verify client registration and authentication variants. No waiver, profile change or external request has been made. |
| Release engineer | Execute [Config OP](../../docs/operations/config-op.md) privately against both stores and reconcile with the declared deployment. Execute Basic OP only once compatible. | Review all conditions, informational skips, manual evidence and the original protected exports. Confirm how providers are represented, test credential cleanup and separate approval of any submission. |
| Authorized representative | Confirm current declaration, fee or waiver, submission, listing and mark requirements. | No signing, payment, external publication, acceptance or permission to market a certified release. RP-initiated logout alone does not qualify for a separate logout certificate under the [approved plan](../../docs/approved-v0.2/09-security-certification.md). |

Next engineering scope is **M09-E**, covering deployment inventory, signed provenance, license and notice decisions, incident procedures, privacy, deletion and evidence retention. Carry the open release decisions into M09-F convergence alongside the existing [browser deferrals](../../docs/amendments/A-009-roadmap-browser-deferral.md), manual accessibility work and capacity gaps.
