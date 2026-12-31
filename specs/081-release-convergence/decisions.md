# Assurance and outstanding decisions

[Requirements](requirements.md) · [M09-D](../079-assurance-evidence/handoff.md) · [M09-E](../080-release-integrity/handoff.md) · [Approved assurance scope](../../docs/approved-v0.2/09-security-certification.md)

FR-16–19/21–25 and NFR-01/08–14. Keep the candidate internal. The review has no independent assessment result, authenticated current finding inventory, approved distribution decision or completed certification. The absence of a supplied report cannot establish zero findings.

## Control allocation

Reconciled every version-qualified ID in the [ASVS 5.0.0 register](../../docs/assurance/controls.csv) with the [review procedures](../../docs/assurance/reviews), [threats](../../docs/assurance/threats.json) and [role register](../../docs/assurance/roles.json). All 345 applicability decisions remain pending and all 345 results remain unassessed. None of the seven roles has an individual recorded. Counts below describe the first source of evidence for each procedure.

| Role | Controls | Candidate regression | Manual source check | External scope |
| --- | ---: | ---: | ---: | ---: |
| ENG | 77 | 28 | 26 | 23 |
| UX | 18 | 4 | 11 | 3 |
| AUTH | 154 | 55 | 79 | 20 |
| API | 21 | 7 | 5 | 9 |
| OPS | 45 | 6 | 16 | 23 |
| DATA | 13 | 6 | 6 | 1 |
| SEC | 17 | 6 | 11 | 0 |
| Total | 345 | 112 | 154 | 79 |

Apply ASVS 5.0.0 Level 3 including all applicable lower levels. Exclusions require evidence and security-owner approval. Assign accountable people privately. Record applicability and rationale per component and configuration, effective controls, automated and manual evidence, residual risk, assessor identity, independent review, reassessment triggers and any allowed exception authority and expiry. Keep reviews of RFC 9700, applicable OAuth and OIDC profiles, NIST SP 800-63B-4 alignment and SSDF practices distinct. A regression reference supplies neither an assessment nor an assurance level.

## Finding disposition

| Observation | Current decision | Owner and closure evidence |
| --- | --- | --- |
| Historical generator override · GHSA-p9q2-3w37-w9wr | The [M09-E T010 correction](../080-release-integrity/verification.md) moved the generator-only minimatch override from 11.0.10 to 11.0.31. | Build and security owners revalidate the [generator](../../eng/contracts/generator-compatibility.md), dependency graph and emitted artifacts on the candidate. |
| Frozen migration producer · GHSA-47j5-f64q-w7xc, GHSA-jhxf-6qff-p2jg and GHSA-fq9x-gv3c-8fxr | The [approved exception](../../docs/approval.md) covers only the named versions in the isolated producer at `38eb41e06d40b6addbe57e3af839f912645e6dea`. It expires at 00:00 UTC on 9 January 2027. | Engineering and security must audit every preparation, block every other finding and reassess before expiry. The active application and release dependency gates require zero known vulnerabilities. |
| GHSA-2xrw-5p2q-h55j in Swagger UI and the contract generator | The [T001 repair](verification.md#t001-verification-interruption-and-dependency-correction) selects js-yaml 4.3.3. The [permanent tests](regressions.md) cover emitted code and receipt integrity. | Engineering and security recheck the actual candidate bundles, incremental publication, notices, generator and current advisories. |
| Vite development server advisory in the [Scalar review](../../eng/contracts/vendor/activation-review-2026-12-30.json) | The reviewed build tool selected 8.3.4. Its affected development server is absent from that configuration. The recorded first patched version is 8.3.7. This scoped assessment does not cover changed inputs or a running server. | Build and security owners review dependency refresh, reproducibility and exposure on any tool, hosting or asset change. Keep both viewers in scope. |
| Security and dependency intake | An [independent review](../079-assurance-evidence/private-review.md) and current [response reconciliation](../080-release-integrity/response.md) are outstanding. Synthetic examples are fixtures. | Security and an independent assessor reconcile all originals, including remediation, disclosure clocks and retests. Unresolved exploitable or uncertain critical or high risk blocks acceptance. Disposition all remaining risks with named authority and dates. |
| Quality gaps | [Intermittent failures](intermittent.md), [uncovered decisions](mutations.md#residual-work), [deferred browser work](browsers.md) and [frontend measurements](coverage.md) remain open. | The two managed-policy-binding cases still need a dedicated mutation distinct from managed-displayed-policy-binding. Engineering and test owners retain the first failure, targeted correction, permanent regression and exact candidate rerun. Reconcile NFR-11 and NFR-12 separately. |
| Human and operational gaps | [Manual journeys](human.md), [workload limits and deployment](operations-review.md) remain unresolved. | Product, accessibility and operations owners reconcile actual results, defects, corrections and independent retests before decisions. |

## External decisions

| Decision | Role and required evidence |
| --- | --- |
| Release profile | Product and security owners resolve the [design dispositions](../../docs/assurance/README.md#releasedesign-dispositions-still-required) for password changes and blocklists, phishing-resistant MFA and recovery, session and consent policy, immediate authority changes, sender constraints, public refresh protection, PAR, confidential authentication and hardware custody. Seek explicit approval for material changes. |
| Assessment and response | Independent assessor and security owner bind the full scope and report to the revision, declared configuration and authenticated deployment. The [control register](../../docs/assurance/README.md) and engineering reviews cannot establish independence. |
| Distribution and provenance | Release engineering, signing authority and legal owners reconcile [provenance](../080-release-integrity/provenance.md), actual registry manifests, SBOM, licenses, notices and nine open decisions on [channel rights](../080-release-integrity/redistribution.md). A rehearsal key cannot authorize a production statement. |
| Privacy and custody | Privacy, records and operations owners decide [processing scope](../080-release-integrity/data-flows.md), [retention and holds](../080-release-integrity/retention.md), deletion after restore and [custody](../080-release-integrity/custody.md). Retain restricted evidence of enforcement, backup exclusions and witnessed disposal. |
| Basic OP | The protocol owner and authorized representative resolve the pinned ordinary-request PKCE mismatch through an authorized process. Preserve mandatory S256 and administrator PAR. Follow [A-001](../../docs/amendments/A-001-certification-sequencing.md). |
| Config OP | The release engineer runs the [pinned plan](../../docs/operations/config-op.md) privately against both providers. Bind original results, informational skips, conditions, versions, cleanup and manual decisions to the declared configuration. |
| Submission and public availability | The authorized representative verifies declarations, fees or waivers, submissions, listings and mark rights. Product and release authorities need completed Basic OP and Config OP certification for public general availability under the approved scope. No external action or approval is recorded here. |
