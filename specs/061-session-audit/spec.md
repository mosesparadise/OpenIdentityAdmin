# M08-A administrator session history

[Approval](../../docs/approval.md) · [FR-11, FR-12](../../docs/approved-v0.2/00-prd.md) · [Ownership](../../docs/approved-v0.2/02-architecture.md) · [Contract](../../docs/approved-v0.2/04-data-api-contracts.md)

An auditor can investigate browser login and logout transitions and session ticket mutations from Audit history. Preserve independent journal ownership and current persisted authorization. Support exact action, outcome and UTC interval filters and bounded continuation. Show only approved labels, time and derived correlation references. Exclude all subject and source bindings, ticket digests, credential material, revisions and generations. Avoid attributing a ticket mutation to an actor. Report and download a reviewed selection using the same safeguards as Platform events. Keep delivery, external logging, retention and cross-store aggregation separate.
