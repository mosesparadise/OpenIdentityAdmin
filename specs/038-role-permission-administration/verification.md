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

## Hosted acceptance

PR #194 merged at `9d83fa70` with the same tree as the verified head `162189aa`. All 149 hosted jobs passed. All 17 modules met the required 90% line and 80% conservative branch coverage floors. [Feature PR](https://github.com/mosesparadise/OpenIdentityAdmin/pull/194) · [Final acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48157372477/job/147829557077) · [Per-module coverage](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48157372477/job/147826819637)

| Verification | PostgreSQL | SQL Server |
| --- | --- | --- |
| Accounts, 58 authentication and 20 administration cases per provider | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48157372477/job/147800824009) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48157372477/job/147800823933) |
| Machine client issuance and management-route denial | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48157372477/job/147800824118) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48157372477/job/147800824095) |
| Provider and migration checks | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48157372477/job/147800823567) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48157372477/job/147800823530) |
| Accounts in Chromium, nine cases per provider | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48157372477/job/147800956388) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48157372477/job/147800956599) |
| Accounts in WebKit, nine cases per provider | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48157372477/job/147800956719) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48157372477/job/147800956741) |

The provider scenarios remove and restore a specialist permission, exercise a member’s access after each commit and check a member who holds the same permission through another role. They cover stale reviews, cancelled and expired commands, loss of the original authority, concurrent confirmation, reused authenticator codes and rollback on audit failure. The migration scenarios verify empty downgrade and refusal to discard a live request or retained audit detail.

In Chromium and WebKit, the Roles journey checks keyboard review, cancellation, issuer-hosted confirmation, stale review recovery and return to the workspace. Both protected documentation viewers share the permission-filtered contract. The generated browser contract contains 65 operations across 46 paths. [Native contracts](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48157372477/job/147800954777) · [Chromium documentation](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48157372477/job/147800954733) · [WebKit documentation](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48157372477/job/147800954893)

Local verification passed all 2,455 host tests, 65 native contract tests, 47 JavaScript contract tests and 184 frontend tests. Both providers also passed the focused HTTP, cleanup and migration cases. The TypeScript declarations and seven shipped assets reproduced. A separate Linux Chromium 151 accessibility check using controlled HTTPS responses reported zero axe violations across four viewport and theme configurations.
