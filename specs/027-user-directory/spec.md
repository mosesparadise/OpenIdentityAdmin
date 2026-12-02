# General user directory

M05-A begins with the FR-05 search journey under the current-authority rules of FR-06. The directory reads ASP.NET Core Identity accounts in the Platform database. A signed-in administrator with the persisted `users.read` permission can find ordinary users and administrators, including disabled accounts. Administrator enrollment describes the caller’s eligibility. It does not determine directory membership.

## Acceptance

1. Open **Users** in the Development administration workspace and search by a literal username prefix. Identity username normalization applies equally to the prefix and stored search key. Return results in a stable order on PostgreSQL and SQL Server. Page size defaults to 25, with a maximum of 100. A further row establishes whether another page exists.
2. Expose only the opaque user ID, username and enabled state of each account, plus paging and observation expiry. A disabled target remains visible to an authorized reader. Credential state, stamps, email, roles, claims and factors stay private.
3. Both the versioned API and the cookie-authenticated BFF require current authority. The API verifies the current caller, source session, native token, client profile and stored grants. Loss of valid authentication gives a 401. A valid caller without the grant receives a 403. Failure to obtain trustworthy current data fails closed. Observing a directory does not renew any authority.
4. The browser clears a previous observation after expiry, logout, denial, invalid data or unavailable authority. Search, empty results and paging are accessible by keyboard. The script uses a same-origin BFF endpoint. Both management contracts describe the fixed `users.read` permission and the protected documentation exposes the operation only to an eligible reader.

## Subsequent M05-A work

User creation and profile editing, role and claim assignment, role-permission administration, disablement, unlock, controlled deletion and recovery initiation each require their own write and failure evidence. Sensitive operations require current authorization, recent MFA, concurrency protection and an atomic audit. Privileged assignment also needs its separate permission. Transitions that might remove the last usable platform administrator must use a transactional survival check on both providers. The application-retirement decision applies to application registrations. The account deletion design must specify the fate of identity records, credentials, grants, sessions and retained audit references.

[Approved requirements](../../docs/approved-v0.2/00-prd.md) · [Management contracts](../../docs/approved-v0.2/04-data-api-contracts.md) · [Existing administrator governance](../008-administrator-foundation/governance-design.md)
