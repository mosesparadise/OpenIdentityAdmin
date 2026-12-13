# Approved documentation index

Start with the [current pilot evidence and gaps](../specs/004-first-party-login/acceptance-matrix.md) and the living [delivery roadmap and task register](roadmap.md) for completed work, the next item, every remaining milestone, requirement mapping and external gates. [Code quality and squash-merge conventions](engineering/code-quality.md) describe repository enforcement.

For lost devices, passwords or recovery codes, follow the [credential loss runbook](operations/credential-loss.md), including when the last administrator loses access.

Version 0.2 and amendment A-001 are approved; [approval.md](approval.md) is the authority record. The baseline snapshot retains its original status wording and is superseded by that approval. These documents specify the complete intended product, not the current implemented capability.

1. [Product requirements](approved-v0.2/00-prd.md)
2. [Reference repository review](approved-v0.2/01-repository-review.md)
3. [Architecture and decisions](approved-v0.2/02-architecture.md)
4. [Protocol and security](approved-v0.2/03-protocol-security.md)
5. [Data and API contracts](approved-v0.2/04-data-api-contracts.md)
6. [Verification and operations](approved-v0.2/05-verification-operations.md)
7. [Spec Kit implementation plan](approved-v0.2/06-spec-kit-plan.md)
8. [Shared design system](approved-v0.2/07-design-system.md)
9. [AI engineering governance](approved-v0.2/08-engineering-ai-governance.md)
10. [Security/certification assurance](approved-v0.2/09-security-certification.md)

Accepted [A-001](amendments/A-001-certification-sequencing.md) changes certification sequencing while preserving mandatory PKCE and the public-release gate. Current foundation [verification](../specs/001-platform-foundation/verification.md), [tasks](../specs/001-platform-foundation/tasks.md) and [AI evaluation](engineering/ai-evaluation.md) report actual implementation evidence separately.

The current [project layout and native MTP guide](engineering/project-layout.md) records the user-requested responsibility groups and xUnit v3 test runner update; [its verification](../specs/001-platform-foundation/verification-mtp-layout.md) records the new matrix separately from historical foundation evidence.

The [ASVS register](assurance/README.md) inventories all 345 official controls with pending applicability/evidence, role ownership and delivery links. Its integrity check does not establish compliance.
