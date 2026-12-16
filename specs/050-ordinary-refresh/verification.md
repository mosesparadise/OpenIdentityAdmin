# Ordinary-client refresh evidence

## What these checks establish

The managed issuer currently supports interactive sign-in. It does not issue ordinary refresh tokens. The [proposed policy](../../docs/amendments/A-012-ordinary-refresh.md) is pending. Test-only observations of native primitives do not constitute an active refresh flow.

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
