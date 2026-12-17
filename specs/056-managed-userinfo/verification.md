# Managed UserInfo verification

The cases use synthetic users and real issuer credentials in disposable fixtures. The application tests use the shipped HTTPS surface and independent store observations. Browser-client protocol tests supply actual Origin headers using HTTP clients. Hosted browser journeys run separately.

| Task | Controls and evidence |
| --- | --- |
| UI01 · FR-09 | BrowserClientJourneyTests checks the discovered URI, subject and email metadata. ManagedUserInfoTransportTests proves a bodyless bearer POST yields the exact same subject as GET. Fixed-profile MetadataTests and existing administrator BFF controls retain the separate non-managed contract. |
| UI02 · FR-09 | UserInfoTransportTests checks raw targets, duplicate credentials, invalid UTF-8, pre-parsed form substitution, length mismatches and HTTP/2 or chunked bodies. ManagedUserInfoTransportTests exercises actual bearer challenges, casing, request and field limits, and independent state after denial. |
| UI03 · FR-04, FR-11 | ManagedConsentHttpTests and UserInfoDisclosure assign identity scopes through the protected management API, then compare the issued identity and access tokens with the current UserInfo fields. ManagedUserInfoDenialTests covers consent text, scope, registration, grant, account and native token changes. ManagedOfflineTests checks prior access denial and API-only introspection after narrowing. |
| UI04 · NFR-08 | BrowserClientJourneyTests checks POST preflight, absent or foreign origin, credentialed requests and valid cookie-free access. PublicDeviceJourneyTests checks the changed current email pair and subsequent revocation. ManagedUserInfoPublicationTests checks response callbacks, commit, cleanup and expiry. |
| UI05 · NFR-02 | [Integration guide](../../docs/operations/managed-userinfo.md). The host inventory includes seven additional cases. The existing dual-provider scenarios retain their original matrix identities. |

## Regression and review decisions

- The original PostgreSQL transport test returned HTTP 400 when the new bodyless POST control expected HTTP 200. The UserInfo-specific adapter now supplies an empty protocol request only for a POST proven to have no entity and no Content-Type. Native bearer extraction, signature checks and the named server authentication scheme still run.
- Architecture and API review separated the outer HTTP 413 size guard from HTTP 400 for malformed forms. The adapter limits actual bytes and validates the exact field before native form extraction. Other endpoint extractors are unchanged.
- Security review led to capturing the original Origin and cookie presence before native authentication and checking them again through publication. The policy check retains its own current registered-origin decision and frozen response.
- Test review identified the importance of differently named disclosure policies, duplicate output keys and fresh browser and device controls. The oracle compares all returned field names including multiplicity.

## Local evidence

The solution built with .NET SDK 10.0.405, zero errors and zero warnings. All 2,511 host cases and 46 selected HTTPS cases passed without skips. The HTTPS run used both PostgreSQL and SQL Server. The full static gate passed, including rejection of the CA5350, IDE0055 and IDE1006 controls.

Reproduce with the repository's locked restore and local HTTPS trust setup.

```sh
dotnet build IdentityPlatform.slnx --no-restore
python3 scripts/check-static-analysis.py --self-test
dotnet test --project tests/backend/IdentityPlatform.Host.Tests --no-build --no-restore
dotnet test --project tests/aspire/IdentityPlatform.Administrator.Tests --no-build --no-restore --parallel none \
  --filter-class '*ManagedUserInfoTransportTests' --filter-class '*ManagedConsentHttpTests' \
  --filter-class '*BrowserClientJourneyTests' --filter-class '*ManagedOfflineTests' \
  --filter-class '*PublicDeviceJourneyTests' --filter-class '*ManagedUserInfoDenialTests' \
  --filter-class '*ManagedUserInfoPublicationTests'
```

## Scope

The approved catalogue permits the subject and explicitly consented current email pair. No new personal attributes, administrator claims, scopes, claim mappings, database migration or browser administration contract changes are included. This is internal development evidence. Production rollout and certification are separate decisions.
