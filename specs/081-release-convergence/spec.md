# M09-F · Release convergence

[Approval](../../docs/approval.md) · [Product requirements](../../docs/approved-v0.2/00-prd.md) · [Release checklist](../../docs/approved-v0.2/05-verification-operations.md#release-checklist) · [Incoming decisions](../080-release-integrity/handoff.md)

## Scenarios

1. A release engineer can trace each R1 requirement to the affected surfaces, lead role, verification source, success and failure expectations and gaps. Check all 25 functional and 14 nonfunctional rows. Retain FR-20 as later parity. Reject silent changes in scope or missing sources. FR-01–25, NFR-01–14.
2. A test reviewer can distinguish declared coverage from observed results. Compare supported providers, real browsers, management contracts, protocol decisions, service boundaries, operations and modules. A missing or partial dimension must remain visible. FR-09/11/16–19/21/22/24, NFR-02/08/09/11/12/14.
3. A quality owner can assess critical mutations and permanent regressions, identify unexplained omissions and carry reproducible fixes into mandatory checks. Preserve failures and retries even if a later attempt passes. FR-21/22/25, NFR-01/05/11/12.
4. A release reviewer can evaluate a specific candidate with independently retained evidence. Account for human journeys, performance, operations, open findings, conformance and owner decisions. Missing authority, incomplete runs and unresolved mandatory work prevent a clean recommendation. FR-17–19/21–25, NFR-01–14.

## Clarified boundaries

Use the approved internal release scope with mandatory PKCE and existing browser and database policies. The [certification dependency](../../docs/amendments/A-001-certification-sequencing.md) remains open. Do not count historical evidence for a new candidate without explicit reconciliation. Treat human, infrastructure, legal and representative decisions as external inputs. No public deployment, declaration, submission or payment is part of the work.
