# Ordinary-client refresh evidence

## What these checks establish

The managed issuer currently supports interactive sign-in. It does not issue ordinary refresh tokens. The owner approved [A-012](../../docs/amendments/A-012-ordinary-refresh.md) for internal development after [PR #227](https://github.com/mosesparadise/OpenIdentityAdmin/pull/227). Test-only observations of native primitives do not constitute an active refresh flow.

| Check | Test and observable result |
| --- | --- |
| OR01 | `ManagedCacheHttpTests` checks discovery for code and sign-in support and the absence of refresh and offline scope. A request for `openid offline_access` with an explicit consent prompt is denied locally before a new interaction. The registration and managed storage digests remain identical. The original code-only request still reaches password entry. |
| OR02 | `ManagedRememberedTests` repeats the offline request after real opt-in to remembered consent. Fresh proof still admits the original sign-in. Neither successful exchange returns a refresh token. |
| OR03 | `ManagedTokenOracle` validates identity and access credentials, including signatures, presented scopes, matching native entries, positive duration, the 300-second limit and earlier interaction or credential expiry. |
| OR04 | `ManagedTokenHttpTests` sends a fresh code in the refresh field using the registered client's Basic credentials. A bounded HTTP 400 response leaves the original code, authority and audit unchanged. The genuine S256 exchange succeeds. |
| OR05 | The same test starts two renewal requests with the actual access token, checks both denials, compares persisted state and verifies UserInfo still accepts the token. These are paired submissions without a server-side synchronization barrier. `ManagedTokenReplayTests` separately verifies real code reuse revokes linked credentials and preserves an unrelated grant. |

## Local runs · 16 December 2026

.NET SDK 10.0.405, OpenIddict 7.7.2, Aspire with PostgreSQL 18 and SQL Server 2022. After `dotnet restore --locked-mode`, build the Administrator test project with `dotnet build -m:1 -nr:false tests/aspire/IdentityPlatform.Administrator.Tests --no-restore`. Use `dotnet test --project tests/aspire/IdentityPlatform.Administrator.Tests --no-restore --no-build --parallel none --filter-class` followed by the quoted class filters in each row.

| Filters | Result |
| --- | --- |
| `*NativeRefreshConcurrencyTests`, `*NativeRefreshLifetimeTests`, `*NativeRefreshStorageTests`, `*NativeRefreshRevocationTests` | 32 passed, zero skipped. Native stages and restricted stores only. |
| `*ManagedTokenHttpTests`, `*ManagedCacheHttpTests`, `*ManagedRememberedTests`, `*ManagedTokenReplayTests` | 10 passed, zero skipped on the corrected run. |

The first managed run passed eight cases and failed both OR04 cases. The assertion expected `unsupported_grant_type`. For a managed Basic request, `ProtocolInferenceGuard` calls `ManagedTokenTransport.ValidateAsync` before authentication or token validation. The transport rejects this form as `invalid_request`. The corrected check requires that exact error. A rejected form offers no evidence of client authentication or active renewal.

The selection and evidence suites passed 53 controls using `python3` with `scripts/test_managed_application_selection.py`, `scripts/test_administrator_selection.py`, `scripts/test_ci_scope.py` and `scripts/test_verify_evidence.py`. The test identities and deadlines are unchanged. The solution build, style, code quality and seeded analyzer controls passed with `python3 scripts/check-static-analysis.py --self-test`.

## Independent review

- Architecture and test review identified an incomplete comparison of the registration and noted that paired client requests cannot prove lock ordering. Added the native registration digest and reserved coordinated races for activation.
- Test review also identified the fixture's private access-token getter. Keep the parsed credential in the test's local variable and set the fixture only for the independent Admin API denial.
- Security and architecture review distinguished administrator enrollment from ordinary account-page proof, and the original refresh scope from a reduced authorization ceiling. The proposal now preserves both boundaries and requires self-withdrawal for eligible subjects.
- Security review identified the need to reconcile durable redemption, explicit authorization revocation and failed publication. The [plan](plan.md) adds those cases and separate offline UserInfo checks after interaction cleanup.

Hosted acceptance requires both provider jobs, the full coverage gate and final workflow acceptance. No production deployment, refresh activation or external security assessment is claimed.

## OR06 · Authority and disabled defaults

The approved permission `applications.offline` is exclusive to PlatformAdministrator. Version four bootstrap writes 28 platform permissions. Upgrades preserve the receipt version and the three specialist bundles. Both platforms reject a full role, permission substitution and malformed permission claim types. Every existing managed confidential web application receives its own disabled offline policy, including retired clients. The schema rejects enabled values, padded mode names and a changed revision. No application grant, consent exception or browser session activates offline access.

### Local evidence · 16 December 2026

.NET SDK 10.0.405 and EF tools 10.0.16. Generated `OfflineAccessAuthority` for both PlatformDbContext providers with the Migrator design-time factories. Used PostgreSQL 18 and SQL Server 2022. Build with `dotnet build <project> --no-restore -m:1 -nr:false`, then run `dotnet test --project <project> --no-restore --no-build --parallel none` with the indicated class or method filters.

| Suite | Filters | Passed |
| --- | --- | ---: |
| Host | `RolePermissionReviewTests` | 12 |
| Persistence | `DeviceKeyUpgradeTests`, `BrowserAuditMigrationTests`, `ConsentPolicyUpgradeTests` | 8 |
| Administrator | Bootstrap creation and process scenarios, pre-factor and padded-owner receipt migration, recognized grant bundles and current population | 30 |
| Administrator | `ApplicationCloneAtomicityTests`, `ApplicationCloneTests`, `ApplicationDetailsHttpTests`, `ApplicationRetirementReferenceTests`, `ManagedCacheHttpTests` | 38 |

All 88 selected cases passed without skips. Repeated the 22 bootstrap process and persisted clone cases against the final build. All passed. The full build, formatting, code quality and seeded controls passed with `python3 scripts/check-static-analysis.py --self-test`. The new host assertion first failed against version three because the expected permission had no owner. The seeded clone faults delete either the source or destination decision after the audit save. The original state survives, no destination commits and an unmodified clone then succeeds. Emergency retirement still succeeds with both decisions missing.

The Python suites for persistence, administrator, application and managed application selection, CI scope and verification evidence passed 67 controls. The mutation verifier passed 67 controls. The host inventory increases by one. No coverage, timing or selection check was relaxed.

### Review dispositions

- Architecture and security review identified the possibility of silently dropping surplus policy rows. Before downgrade, compare actual policy owners with eligible IDs in both directions and check the initial state. A machine-client row or missing web row now blocks rollback. Both provider tests compare full snapshots after refusal.
- Security review identified padded claim types and SQL Server role references that could compare equal under provider rules. The migration rejects ambiguous bindings before changing the bundle. Tests exercise a mixed-case claim with leading and trailing whitespace and a padded SQL Server role ID.
- Test review requested a same-size permission substitution. Replace a required permission with an unrelated value and verify all predecessor rows, role version, authority revision and migration history survive refusal. The strengthened eight-case persistence suite passed on both providers.

[Operator instructions](../../docs/operations/administrator-accounts.md#offline-access-authority-upgrade) · [Remaining A-012 stages](tasks.md)

### Grant target fixture

The [first hosted run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49779441385) caught a setup failure on PostgreSQL and SQL Server. The missing-owner scenario in `GrantTargetHttpEvidence.PolicyDenialsAsync` tried to delete the lifecycle row while the offline policy still referenced it. Both providers enforced the new restrictive foreign key. The fixture now removes and restores the exact pair in dependency order with one save per change. The negative-operation snapshot also includes offline policies. Production constraints and grant behavior are unchanged. All eight local `GrantHttpTests` cases passed across the two providers after the correction, bringing the local selection to 96 passing cases. The code-quality controls passed again.
