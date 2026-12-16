# Ordinary-client refresh evidence

## What these checks establish

The default managed issuer profile supports interactive sign-in and keeps ordinary refresh disabled. OR07–11 exercise a separately opted-in issuer. The owner approved [A-012](../../docs/amendments/A-012-ordinary-refresh.md) for internal development after [PR #227](https://github.com/mosesparadise/OpenIdentityAdmin/pull/227). Test-only observations of native primitives do not constitute an active refresh flow.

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

## OR07–11 · Internal managed renewal

| Stage | Evidence and boundary |
| --- | --- |
| OR07 · Operator review | `ApplicationScopeHttpTests` and `ConsentHttpEvidence` cover direct API and BFF decisions, both permissions, current MFA, stale review, approval and withdrawal. `ApplicationScopeContractAssertions` checks the v1 source for the two documentation viewers. `ConsentPolicyUpgradeTests`, `BrowserAuditMigrationTests` and `DeviceKeyUpgradeTests` cover migration history and rollback boundaries. |
| OR08 · Separate user decision | `ApplicationScopeBrowserTests` uses keyboard controls and both themes through the relying party. `ManagedOfflineTests.Given_OptionalOfflineAccess` verifies that signing in once yields no refresh and withdrawing the approved family leaves the earlier sign-in valid. |
| OR09 · Current authority | `Given_OfflineDisclosure` requests the current email after removing the original login, drops the API audience, challenges restoration, omits scope and ends renewal. A service-only subset drops the identity token and UserInfo. `RequireCutoffAsync` checks equality at the eight-hour deadline. |
| OR10 · Rotation | `Given_RedeemedRefresh` observes durable consumption on another connection, injects an audit failure, checks rollback and simulates lost acknowledgement of committed issuance. Recovery begins with a new approval. |
| OR11 · Replay and withdrawal | `Given_ReviewedWebClient` exercises wrong client proof, sequential replay and a failed revocation audit. `Given_TwoIssuers` waits for two independent connections on the governance lock, checks native revocation including any successor, renews the unrelated family and uses `ConsentCommitObservation` to bound both issuers’ first UserInfo denials after client withdrawal to five seconds. |

### Review and limits

- Architecture and security review led to independent final reads of the native permission and reviewed registration. Check authenticated ownership before replay effects, even during temporary account ineligibility. Keep durable consumption and blocking separate from later fallible work.
- The initial review missed a compatibility failure caught by the trusted Git baseline in [the first hosted run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49811464559). Preserve the original sign-in operation and permission. Publish separate `access-policy` operations for combined review, require both permissions and bind each review digest to its route. The original operation cannot overwrite an active offline approval. Test review called for actual provider transactions and independent state observations. Use the managed test inventory and deterministic two-host waiters.
- UX and performance reviews identified the short withdrawal list, ambiguous controls, mixed SQL Server collations and orphaned pending decisions. The list now uses the managed authorization limit, each control refers to the client and deadline, mixed comparisons use the provider’s identity collation and retained-login cleanup removes only expired, unlinked and unblocked approvals. Renewal and revocation link to the original audit correlation.
- The five-second test measures platform UserInfo on two isolated issuers. It does not establish throughput at the full 20,000-token limit. Native budget checks still read bounded metadata under the governance lock. Existing offline validators may accept a signed access token through expiry plus clock skew. No external assessment, production activation or conformance claim.

The same run exposed a response check that depended on an optional native flag. Require the identity token according to the effective OpenID scope, including in the signed-lifetime unit scenario. A service-only subset still excludes identity output.

### Local verification on 16 December 2026

- Used .NET SDK 10.0.405, EF tools 10.0.16, the real PostgreSQL and SQL Server Aspire fixtures and OpenIddict 7.7.2. Ran the Administrator project through native MTP with `--parallel none` and class filters. The four `ApplicationScopeHttpTests`, ten `ManagedOfflineTests` and two `KeyedWebJourneyTests` cases passed across the two stores. The keyed journey waits for an unused TOTP before starting its final interactive sign-in and sends a fresh signed client assertion for each exchange. The default fixture has a 20-minute credential. A one-day credential independently proves the eight-hour ceiling and denial at equality.
- With `IDENTITY_TEST_BROWSER=chromium`, both `ApplicationScopeBrowserTests` cases passed in an isolated rerun. The first local run timed out on administrator sign-in during concurrent solution compilation. Kept the original sign-in and test deadlines.
- A mixed-collation SQL Server comparison originally prevented listing personal grants. Both providers also exposed native omission of the response scope for an exact requested subset. The issuer now supplies an absent scope from the effective principal before the formatter and verifies the exact final fields. Both regressions passed on both stores.
- Ran the four contract generation tests, `python3 scripts/export_api_contracts.py`, contract generation and checks, the UI build and checks and all six frontend suites (190 tests). Updated the required inventory from MTP discovery (3,291 Administrator cases). Ran the provider, administrator, application, browser session, lifecycle, protocol admission, managed application, CI scope, verification evidence and mutation verifier controls.
- Hosted coverage, mutation runs and remaining browser engines belong to the pull request’s complete verification run. No production endpoint or external credential was used.

After separating the routes, the trusted baseline accepted all five files against main at `1059d916`. All 48 contract package tests, four generation tests, 190 UI tests, four response-lifetime unit cases and six protected document and management HTTP cases passed locally. All eight provider migration cases passed. The solution build and static-analysis controls passed after an incremental build populated the local build cache.

### Sample profile navigation

The [second hosted run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49815626707) recorded a successful profile POST and then a timeout at the browser URL wait during the PostgreSQL Chromium clone scenario. Register the main-frame navigation wait before keyboard submission and join it with the exact POST observation. Preserve the destination, HTTP status, visible profile, resource, storage and layout checks and all deadlines. Local AppHost compilation succeeded. The local container build could not restore NuGet dependencies, so use the hosted sample jobs for that runtime evidence.
