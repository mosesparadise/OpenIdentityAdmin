# M08-A operational diagnostics

[Approval](../../docs/approval.md) · [FR-12](../../docs/approved-v0.2/00-prd.md) · [Ownership](../../docs/approved-v0.2/02-architecture.md) · [Operations](../../docs/approved-v0.2/05-verification-operations.md)

An operator needs to distinguish absent polls, delayed jobs, repeated delivery failures and unavailable observations from idle service. Show bounded estimates for grant and deletion jobs and enabled audit ledgers. Preserve store isolation, live delivery semantics and recovery evidence. Limit telemetry to fixed categories and numeric aggregates. A collector failure must not become a processing dependency. No public routes, schema changes, external paging configuration or production actions.
