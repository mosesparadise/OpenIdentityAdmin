# M08-A audit retention planning

[Approval](../../docs/approval.md) · [FR-12 and NFR-10](../../docs/approved-v0.2/00-prd.md) · [Lifecycle rules](../../docs/approved-v0.2/04-data-api-contracts.md) · [Operations](../../docs/approved-v0.2/05-verification-operations.md)

An operator needs to model an audit retention period without changing a journal, handoff, file, session, job or database schema. For each journal, inspect a bounded oldest window strictly before one UTC cutoff and report aggregate dispositions and truncation. Undelivered evidence and known relational, operational and correlation dependencies must remain protected. A result is a review estimate only. Fail the entire report on an unreadable or incompatible store. Legal retention approval, deletion, downstream acknowledgement, operational log management and tamper evidence remain separate.
