# Search persisted Identity roles

An administrator opens **Roles** in the Development workspace to find the opaque ID and name of an Identity role and see whether it is a reserved administrator role. FR-06 requires server-enforced role administration. The existing `roles.read` grant governs directory visibility.

## Acceptance scenarios

1. A reader finds persisted custom and reserved roles using a literal normalized name prefix and bounded pages. The directory orders by normalized name and then ID. Empty results are distinguishable from unavailable data.
2. Removing the current reader's grant denies the next read, including through an existing browser session. Role membership and the `users.read` grant alone confer no access. Each viewer filters the role operation by the same permission.
3. Each row contains only ID, display name and reserved status. Responses are non-cacheable and bounded by the original credential and session deadlines. Changes of browser identity, expiry and page suspension clear observations.
4. Search, paging, keyboard focus and status feedback work through the Roles workspace on both retained engines. The directory is read-only. Role creation, assignment, claims and permission changes remain separate M05-A work.

[Approved requirements](../../docs/approved-v0.2/00-prd.md) · [Management contracts](../../docs/approved-v0.2/04-data-api-contracts.md)
