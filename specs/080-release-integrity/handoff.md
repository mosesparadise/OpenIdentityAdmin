# M09-E engineering handoff

[Roadmap](../../docs/roadmap.md) · [Tasks](tasks.md) · [Scope](spec.md) · [Verification](verification.md) · [Reproduce](quickstart.md)

**Release remains open.** The engineering work supports a candidate review. The current evidence does not identify an approved deployment, a production signer, legal clearance or a complete assurance assessment. Keep the candidate private.

## Rehearsal on 30 December 2026

| Scope | Observation | Limit |
| --- | --- | --- |
| Delivery through T019 | Matched each of the first 19 squash trees and titles to its tested branch and verified consecutive parents. Fourteen full workflows passed 155 jobs each. Five documentation workflows passed four selected jobs each. | The final handoff has its own review and documentation checks. Preserve [earlier failures](verification.md) for triage. A later successful run does not resolve their causes. |
| Last full workflow | [PR #372](https://github.com/mosesparadise/OpenIdentityAdmin/pull/372) head `c146c733` and tested merge build `18694f21` match the tree of squash `095df656`. [Release job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52735171407/job/163255570454) verified the signed statement, isolated recovery, installation and upgrade on both databases. [Assurance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52735171407/job/163255480035) included 11 retention and 16 custody controls. | The rehearsal key and workspace were disposable. A different revision, configuration or artifact set requires fresh evidence. Tree equality does not transfer a signature to another revision. |
| Local checks | 218 release, recovery and scope cases plus 176 assurance, conformance tooling and scope cases. Counting the eight shared scope cases once gives 386 distinct checks. | Local content and asset fixtures used the retained M09-B host publication. Full installation used the hosted build above. |
| Inventory and signing | Rechecked a synthetic 755-component CycloneDX 1.6 bill against the official schema offline. Regenerated the same 14-subject statement twice. Separately verified a disposable signature after removing the private key. Rechecked the nine open redistribution entries. | The composite exercise includes rehearsal image identities and historical package observations. Its counts and digests must never be used as a current deployment inventory. |
| Response and privacy | Replayed unresolved triage, late correction and stale scope. Compared all 83 mapped tables per provider and rejected missing, repeated and additional entries. Reviewed the [incident](../../docs/operations/identity-incident.md) and [account closure](../../docs/operations/deletion-recovery.md) exercises. | Database mappings cannot prove off-host coverage. The restore query ran against constructed deletion checkpoints. Physical restore tested synthetic revocations. |
| Schedules and custody | Replayed retention, expiry, hold, release and conflicting decisions. Verified the private CLI with a retained file and a synthetic past receipt. Changed grants, open permissions, held disposal and substituted bytes failed. | Exercises used disposable records. No live contact, access changes, production signing, publication or data destruction occurred. |

## Reproduce before evaluating a candidate

Use the pinned toolchain and a trusted isolated checkout. Follow the [packaging procedure](../077-release-packaging/quickstart.md) and [release checks](quickstart.md). For the local test inventory, set `hosts` to the absolute prepared host directory containing `release.json`. Run from the root in Bash.

```bash
set -eu
for suite in scripts/test_release.py \
  scripts/test_release_{manifest,inventory,javascript,browser,external,sbom,provenance,signing,rehearsal,licenses,images,system}.py \
  scripts/test_release_{recovery,postgres_restore,sqlserver_restore,replacement,rollover}.py \
  scripts/test_{inspect_images,supply_chain,contract_supply_chain,ci_scope,config_op}.py \
  scripts/test_assurance*.py
do
  python3 "$suite"
done
for suite in scripts/test_release_{contents,assets}.py
do
  python3 "$suite" "${hosts:?Set the prepared host directory}"
done
python3 scripts/check_assurance.py
python3 -m scripts.assurance.reviews
python3 scripts/check-ai-instructions.py
```

Use the [build definition](provenance.md) and the independent trust inputs for the exact candidate. Keep the originating materials, original manifest, package, image identities, seven reports, bill, statement, signature, key history and verification record together under restricted custody. Keep signing secrets separate. Check deployed registry manifests independently of local image configuration digests. Rehearse hold and scope changes with synthetic fixtures before reviewing private records.

## Decisions for M09-F

| Owner | Outstanding evidence and action | Closure rule |
| --- | --- | --- |
| Release engineering, OPS and security | Complete all [16 external observations](quickstart.md#external-deployment-inventory) per deployment, review support and configuration, reconcile the actual package and registry images, authorize the signer and verify the exact statement independently. | Stop on drift, unknown components, stale trust or missing subjects. Rebuild and reverify changed inputs. |
| Product owner, engineering and authorized legal reviewers | Resolve [L01–L09](redistribution.md) including project terms, two Microsoft package reviews, required notices, runtime and provider rights. | Retain the approved distribution scope, attributed materials and evidence for each decision. Keep distribution closed until cleared. |
| Security and incident command | Recheck current advisories, [triage deadlines](response.md), residual findings, retests and [disclosure readiness](../../docs/operations/vulnerability-response.md). Validate contact lists, actual notification clocks, revocation bounds and recovery with external dependencies. | Resolve critical and high risk, disposition every remaining issue with authority and dates, and demonstrate real response readiness. |
| Data, privacy, service and records owners | Verify [processing flows](data-flows.md), [notices and requests](../../docs/operations/privacy-review.md), approved [schedules](retention.md), holds and actual cleanup. Reconcile deleted subjects and downstream copies through recovery. | Resolve jurisdiction, processor and retention decisions. Demonstrate enforcement including copies, exceptions and independent checkpoint continuity. |
| Evidence custodians and independent reviewers | Reconcile [custody](custody.md) to independently retained sources, access decisions, backup exclusions and witnessed disposal. | Demonstrate authenticity, completeness, restricted access, recovery and actual disposal where required. |
| Quality, operations and product owners | Carry forward [M09-A human reviews](../076-interface-journeys/tasks.md), [M09-B operations](../077-release-packaging/verification.md), [M09-C capacity constraints](../078-capacity-evidence/findings.md) and the [M09-D assessment and certification register](../079-assurance-evidence/handoff.md). | Complete the requirement, browser, provider and operations matrix, including Windows, accessible journeys, independent reviews, load, availability and production drills. Keep the 345 unassessed controls visible. |
| Protocol owner and authorized representative | Resolve Basic OP compatibility under [A-001](../../docs/amendments/A-001-certification-sequencing.md) and complete official Config OP work. The representative owns Foundation submissions, declarations, fees or waivers, listings and mark permissions. | Public launch under the approved scope requires completed Basic OP and Config OP certification for the actual declared configuration. Remain internal until resolved or separately amended. |

**Start M09-F with the requirement matrix.** Bind each requirement and critical decision to the exact candidate, affected providers and browsers, positive and negative cases, permanent regressions, mutation results, open findings, owner and evidence. Include the intermittent workflow failures and corrected dependency advisory in the disposition list. Keep human review, external certification, submission authority and release approval distinct.
