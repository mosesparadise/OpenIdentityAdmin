# M09-C · Performance and capacity evidence

[Development approval](../../docs/approval.md) · [Product requirements](../../docs/approved-v0.2/00-prd.md) · [Verification and operations](../../docs/approved-v0.2/05-verification-operations.md) · [Roadmap](../../docs/roadmap.md)

1. An operator can reproduce the proposed workload on each database provider, see whether the deployment and active limits can support it, and distinguish a diagnostic run from reference evidence. NFR-02/03/04/11.
2. An engineer can schedule independent authenticated management and token requests at fixed arrival rates. Every scheduled operation has an outcome, including a missed start. Report throughput, latency, errors and resource use by provider and operation without exposing credentials. FR-01/03/12/17, NFR-04/08.
3. A reviewer can observe committed authority changes across warm instances under traffic. Fail closed on stale access, missing observations or loss of an unaffected control. Keep current database, credential, grant, MFA and audit checks. FR-05/09/10/11, NFR-05/08.
4. An operator can measure downtime from monitoring coverage and investigate capacity constraints. Preserve failed and incomplete results. Evidence from test hosts alone cannot establish monthly service availability or release readiness. FR-18, NFR-07/11.

## Clarifications

Use client credentials for the repeatable machine exchange. Report the refresh fraction explicitly as zero for that stream. Exercise refresh races separately. Count the million historical rows across tokens and audit records together. These are measurement choices open to revision, with the agreed targets unchanged. Use only disposable local fixtures. A run may demonstrate a blocker and still provide useful diagnostics. Never treat an infeasible or unexecuted run as meeting an objective.
