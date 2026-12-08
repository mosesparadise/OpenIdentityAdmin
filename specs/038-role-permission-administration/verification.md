# Administer specialist-role permissions

Open **Roles**, choose a specialist role, and select **Manage permissions**. Directory search requires `roles.read`. An administrator can also open the editor by role ID. The editor requires both current grants, `roles.permissions` and `administrators.assign`.

The editor distinguishes the product catalogue from the role’s current grants. Choose one permission and review the proposed removal or restoration. **Continue to issuer** opens the sign-in service, which displays the role, permission and direction. Use the password and an unused authenticator code on that page to confirm, or cancel the pending request there. Use **Return to Roles** and open the role again to read the resulting grants. Members can still receive the same permission from another recognized role.

## Management clients

- Read `GET /api/v1/roles/{id}/permissions` and retain its strong ETag. A review contains the role ID and name, allowed permissions, current grants and expiry.
- To remove `audit.read` from Auditor, send `{"permission":"audit.read","add":false}` to `PUT /api/v1/roles/{id}/permissions` with the reviewed ETag in `If-Match`. Set `add` to `true` to restore a missing grant. The versioned API returns `202 Accepted` with a handle and expiry. At that point the requested permission change is still pending.
- The issuer confirmation requires the same human subject and issuer session that admitted the command. A copied handle cannot authorize the write. The cookie-backed BFF generates the link from the configured issuer and requires a permission-specific antiforgery token on PUT. Both Scalar and Swagger UI use the caller’s current permission-filtered contract.
- Reload after a stale review. If the confirmation response is interrupted, read the role again before deciding whether another command is necessary. A pending command lasts at most five minutes, bounded by its original authority deadline. Restoring or removing a permission affects the role’s current members at their next authorization check.

## Persistence

Each provider adds a pending-command table and an audit detail linked to the accepted governance event. The detail records the product permission and the reviewed authority revision. Existing deployments apply the platform migration through the normal Migrator. A downgrade is refused while a live confirmation or any retained permission audit detail exists.

[Specification and acceptance scenarios](spec.md) · [Delivery tasks](tasks.md)
