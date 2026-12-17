# Managed logout verification

[Integration guide](../../docs/operations/managed-logout.md) · [Delivery register](tasks.md)

| Task | Evidence |
| --- | --- |
| LO01 · FR-02, FR-09 | ManagedLogoutRegistrationTests exercises opt-in and invalid destinations. ManagedLogoutTests creates a confidential web client through the protected management API and reads its exact return URL. Editor tests and the hosted application and device journeys cover profile changes. Clone input omits the return. |
| LO02 · FR-09 | ManagedLogoutTests discovers the issuer endpoint and exchanges a real code. The journeys check GET and form initiation, local rejection and native state-only return. Existing issuer logout tests retain the fixed administrator profile. |
| LO03 · FR-07, FR-12 | A different issuer-created browser binding cannot authorize sign-out. After confirmation, the tests inspect the terminal browser marker and single audit, reject replay and check the same access token at UserInfo. Concurrent confirmations produce one winner. |
| LO04 · NFR-08, FR-09 | Cancellation, foreign origin, invalid antiforgery data, competing header and form proofs, an altered page response, an audit failure after save and expiry exercise the local failure paths. The tests compare persisted state before and after failures. |
| LO05 · NFR-02, FR-25 | Six additional provider cases in the administrator inventory and nine additional host cases. Contract checks include the generated browser surface. The operator guide covers credential handling, return correlation and the separate lifetime of offline credentials. |

## Review and regressions

- API and architecture review led to explicit validation on registration readback, a separate return for each clone and a destination digest in the confirmation binding. An edit cannot reuse a registered sign-out URL for sign-in.
- Security and UX review added the origin-bound POST path, ambiguity checks and cancellation. The issuer seals the proof so its review form need not repeat the raw ID token. The original browser must still confirm. GET can leave the token in browser history.
- The first valid managed GET failed with HTTP 503 because store selection excluded the managed branch. The issuer now admits the managed request through its native validation guard. Confirmation then failed on both providers because native formatting ran after the storage phase closed. Formatting and sealing now run inside the phase. The issuer rechecks authority, commits and completes cleanup before publishing the response.
- Test review added a second browser with a real issuer binding, concurrent decisions and online access checks. Protocol journeys use HTTPS clients with distinct cookie jars. Simulated Origin headers do not establish browser-specific cookie behavior or manual accessibility results.
- The first hosted run rejected a stale application lifecycle mutation fixture. Both sides now include the new registration field. The mutation still removes only the three checks for enabled applications. All 67 mutation harness tests passed locally.

## Local checks

Using .NET SDK 10.0.405, the solution built with zero warnings and errors. Static analysis and its seeded controls passed. All 42 selected HTTPS cases passed across PostgreSQL and SQL Server without skips. The .NET host suite passed 2,520 cases. The non-browser contract suite passed 65 cases and the Node contract suite passed 48. The UI build and generated asset checks passed with 190 UI tests across six runs. All 35 selection tests passed.

```sh
python3 scripts/test_mutations.py
python3 scripts/check-static-analysis.py --self-test
dotnet test --project tests/backend/IdentityPlatform.Host.Tests --no-build --no-restore
dotnet test --project tests/aspire/IdentityPlatform.Administrator.Tests --no-build --no-restore --parallel none \
  --filter-class '*ManagedLogoutTests' --filter-class '*IssuerLogoutTests' --filter-class '*IssuerLogoutBoundaryTests' \
  --filter-class '*ManagedUserInfoTransportTests' --filter-class '*ManagedConsentHttpTests' --filter-class '*ManagedOfflineTests'
```

## Scope

Only a newly opted-in shared-secret web registration can use this profile. The issuer ends the presented login while preserving consumed grant history. No schema migration, production activation, certification or browser-wide sign-out is included.
