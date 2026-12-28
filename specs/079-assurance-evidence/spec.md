# M09-D · Assurance evidence for the identity platform

[Approval](../../docs/approval.md) · [PRD](../../docs/approved-v0.2/00-prd.md) · [Assurance plan](../../docs/approved-v0.2/09-security-certification.md) · [A-001](../../docs/amendments/A-001-certification-sequencing.md)

## Scenarios

1. **Review outstanding work.** A security owner can account for all 345 ASVS 5.0.0 controls, including lower levels, conditional features, historical evidence, missing assignments and decisions. Reject an invalid register before reporting. FR-25, NFR-01/08/13.
2. **Reproduce a review.** An engineer can go from a requirement to the affected source, a named regression or a specific manual check, and the remaining question for the assessor. Check the complete 17-chapter and 80-section inventory. Flag gaps explicitly. FR-21/25, NFR-01/08/13.
3. **Prepare independent assessment.** An assessor can distinguish reviewed regressions from outstanding findings and retests, and separate release blockers from lower-severity risks with owners and deadlines. FR-25, NFR-01/13.
4. **Reconcile conformance evidence.** A release engineer can check private suite receipts, compare product and configuration identity across PostgreSQL and SQL Server, and prepare an internal Basic OP and Config OP handoff. Reject substitutions, incomplete runs and unsupported success claims. FR-17/25, NFR-08/13.

## Clarifications and limits

Use the approved R1 scope and current engineering evidence. Only designated owners can decide applicability or grant exceptions. Keep candidate evidence separate from decisions. Require actual independent work before attributing assessment results. A-001 prevents a Basic OP submission under the pinned suite and leaves Config OP distinct. No PKCE exemption, unreviewed profile change, external communication, publication, fee or release authorization. Existing private operations require suitable isolated infrastructure.
