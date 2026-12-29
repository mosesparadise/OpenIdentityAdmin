# M09-E · Release integrity and data stewardship

[Approval](../../docs/approval.md) · [Requirements](../../docs/approved-v0.2/00-prd.md) · [Assurance](../../docs/approved-v0.2/09-security-certification.md) · [Packaging](../077-release-packaging/quickstart.md) · [Open security decisions](../079-assurance-evidence/handoff.md)

## Accepted scenarios

1. A release engineer can identify the published components of a specific build and the external deployment inputs, including databases, runtime and OS. Reconcile the inventory with locked dependencies and actual artifacts. Reject missing, substituted or conflicting evidence. FR-18/25, NFR-01/08/14.
2. A custodian can prepare a private software bill of materials, bind the subject and build inputs to provenance, sign it with an authorized key and verify it against independent trust. Detect subject or signer substitutions and isolate rehearsal keys. FR-18/25, NFR-01/08/11.
3. Release and security owners can inspect notices and license obligations, triage vulnerabilities, rehearse incident response and track missing decisions. Unknown or overdue work remains visible even when automation succeeds. FR-25, NFR-01/08.
4. Operations and data owners can trace personal data, evaluate proposed retention and deletion against holds and dependencies, and protect evidence through handoff. No record is deleted or legal decision implied by a rehearsal. FR-05/12/25, NFR-08/10/11.

## Clarifications

Use the approved single-region release model, existing five-host package and both supported stores. Distinguish distributed components, engineering tools and deployment-specific services. Protect private evidence and keep outputs bounded. Use disposable fixtures for exercises. Preserve the approved security and release gates. License selection, redistribution clearance, jurisdiction, retention exceptions, live incident notification, production signing and deployment belong to authorized owners.
