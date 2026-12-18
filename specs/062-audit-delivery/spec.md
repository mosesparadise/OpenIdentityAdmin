# M08-A durable audit delivery

[Approval](../../docs/approval.md) · [FR-12](../../docs/approved-v0.2/00-prd.md) · [Ownership](../../docs/approved-v0.2/02-architecture.md) · [Atomicity](../../docs/approved-v0.2/04-data-api-contracts.md) · [Operations](../../docs/approved-v0.2/05-verification-operations.md)

Operators can enable delivery to a private filesystem on each owning service. Committed journal entries, including existing history and late commits, remain the source of truth. Handoff must survive concurrent processors, lost acknowledgements, outages, poison records and restarts without repeating a business mutation. Only the reviewed event projection and a stable derived event key may leave the store. Downstream forwarding, retention, tamper evidence, deployment and production workload measurements are separate work.
