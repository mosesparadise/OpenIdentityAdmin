# Interoperability verification

[Tasks](tasks.md) · [Endpoint and grant matrix](../../docs/operations/protocol-interoperability.md) · [Private Config OP procedure](../../docs/operations/config-op.md)

| Task | Oracle and evidence |
| --- | --- |
| IO01 · FR-09 | ManagedInteroperabilityTests.Given_ManagedIssuer_When_Discovered_Then_OnlyEnabledCapabilitiesArePublished compares both metadata aliases against independently enumerated endpoints, grant, response, authentication, algorithm, scope and claim sets. It checks public JWKS, refresh opt-in and an administrator issuer sharing a pilot. The existing pilot MetadataTests exercise the standalone subset. |
| IO02 · FR-09 | The grant matrix links native, browser, confidential, machine, device and offline journeys. ManagedTokenClaimTests and AdministratorPrincipalTests constrain claims independently of metadata. ManagedUserInfoTransportTests verifies the actual bearer interface. No catalogue assignments or authentication secrets belong in discovery. |
| IO03 · FR-09, NFR-02 | ManagedInteroperabilityTests.Given_DisallowedTransportOrGrant_When_Requested_Then_NoAuthorityChanges exercises invalid methods, media, implicit, hybrid and password requests against the live managed issuer and compares the durable state digest. ManagedLogoutTests and IssuerLogoutTests retain positive and negative confirmation coverage. |
| IO04 · NFR-04, NFR-08 | ManagedInteroperabilityTests.Given_AccountCapacityHeld_When_ForwardingIsSpoofed_Then_ProtocolAndDiscoveryAreLimited holds the actual concurrency budget, checks 429 and releases permits before testing recovery. ProtectionTests covers the fixed window and liveness. No real load balancer or distributed throttling is inferred. |
| IO05 · FR-25, NFR-13 | scripts/test_config_op.py exercises the private runner with synthetic results. The runner requires independent plan and module receipts from PostgreSQL and SQL Server. The hosted assurance job exercises its offline controls. The Foundation plans remain separate. |

## Findings and decisions

- On PostgreSQL before correction, the device and PAR metadata both inherited all token authentication methods. Device accepts only public clients. PAR requires Basic or an administrator assertion. Both token and PAR now identify RS256 for assertions. The administrator ID token's sid and amr were missing from discovery. The fixed pilot remains isolated.
- The initial HTTPS probe returned 503 for wrong JWKS methods and unframed end-session input. The issuer now returns a sealed local 405 for unsupported metadata methods and 400 for missing logout framing. The existing protected review and native authorization decision still apply to admitted requests.
- Architecture review identified that reading HasFormContentType can install the very form feature that the logout parser rejects. Both checks now use the header-only parser. Test review added the combined pilot graph, alias checks, unique public key identifiers and exact bearer and client errors. A password probe missing client credentials returned 401. The permanent test uses the genuine registered client with synthetic form credentials.
- Security review identified the shared process budget and its capacity implications. The metadata routes now share that admission protection. Compliance review added in-memory condition log validation and explicit deployment prerequisites. Production proxy, sustained throughput, distributed limits and actual certification remain release work.

## Reproduction

Use .NET SDK 10.0.405 and the repository's OpenIddict 7.7.2 packages. HTTPS clients use the disposable administrator fixture, synthetic clients and trusted local certificates. The protocol checks exercise HTTP directly. They make no manual browser or accessibility assessment.

```sh
python3 scripts/test_config_op.py
python3 scripts/test_ci_scope.py
python3 scripts/test_mutations.py
python3 -m unittest discover -s scripts -p 'test_*selection.py'
python3 scripts/check-static-analysis.py --self-test
dotnet test --project tests/backend/IdentityPlatform.Host.Tests --no-restore \
  --filter-class '*ProtectionTests' --filter-class '*AdministratorPrincipalTests' --filter-class '*ProtocolHostingTests'
dotnet test --project tests/aspire/IdentityPlatform.Administrator.Tests --no-build --no-restore --parallel none --filter-class '*ManagedInteroperabilityTests' --filter-class '*ManagedLogoutTests' --filter-class '*IssuerLogoutTests' --filter-class '*IssuerLogoutBoundaryTests' --filter-class '*ManagedUserInfoTransportTests'
```

## Local results

The solution built without warnings or errors. Static analysis and the three seeded enforcement checks passed. All 71 selected host cases and 28 selected HTTPS cases across both providers passed with zero skips. The inventory contains 3,303 administrator cases, including six new provider-specific cases. All 96 selection checks, 67 mutation harness checks, eight CI scope checks and seven synthetic Config OP controls passed. The filtered optional runner entry point selected exactly one case per provider in the native inventory.

## Evidence boundary

The official GitLab API supplied the release digest. The environment returned HTTP 403 for the registry connection. No official Config OP result was obtained. [A-001](../../docs/amendments/A-001-certification-sequencing.md) keeps Basic OP blocked pending compatibility with mandatory PKCE. No profile was relaxed, submitted or certified.
