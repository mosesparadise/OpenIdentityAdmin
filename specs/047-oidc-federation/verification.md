# External sign-in guide

## Operator setup

External sign-in defaults to off. Use an issuer with [protected keys and persistent Data Protection](../../docs/operations/issuer-protection.md), the administrator protocol and ordinary accounts (`AccountRecovery:Enabled`). Use a dedicated confidential client at one trusted OpenID Connect provider. Register exactly the local HTTPS issuer origin followed by `/account/external/callback`. Require authorization code, query response, S256 PKCE, client secret basic, a signed RS256 ID token with nonce and a single audience, and the RFC 9207 `iss` response parameter. The client requests only `openid` with `prompt=login`. The provider must support fresh authentication, stable case-sensitive subjects that are never reassigned, and the configured client authentication method.

Set these AuthServer configuration keys consistently across replicas. For environment variables, replace each colon in the setting name with two underscores.

| Key | Value |
| --- | --- |
| `Federation:Enabled` | Set to `true` only after configuring all values and testing protected delivery. |
| `Federation:Issuer` | Exact canonical HTTPS issuer, for example `https://id.example.test/`. Include the trailing slash for a root issuer. Use a separate DNS host from the local issuer. |
| `Federation:AuthorizationEndpoint` | Fixed HTTPS authorization URL under the same authority as the external issuer. |
| `Federation:TokenEndpoint` | Distinct, fixed HTTPS token URL on that authority. No queries, fragments, redirects or credentials in these URLs. |
| `Federation:ClientId` | Dedicated provider registration identifier, at most 128 visible ASCII characters. |
| `Federation:ClientSecret` | Provider-issued secret, 32 to 512 visible ASCII characters, from protected configuration. |
| `Federation:SigningPublicKey` | Base64 of DER SubjectPublicKeyInfo for the trusted RSA signing **public** key, 2048 to 4096 bits. Verify it out of band. |
| `Federation:StateKey` | Base64 of 32 random bytes from a secret store. Use a distinct key per environment and purpose. |

Restrict outbound DNS and network access to the approved public provider and port. Block internal, link-local and metadata destinations at the egress boundary. There is no discovery, remote key retrieval or userinfo request. The client rejects token redirects and compressed responses and uses no proxy, cookies or automatic retries. Keep browser and proxy logs free of callback queries, headers, bodies and credentials. Preserve the exact issuer host and HTTPS scheme. Synchronize UTC across the issuer and provider.

Native client state uses the existing OpenIddict token table. New departures reclaim up to 64 expired, unrelated-to-grants state entries per attempt. The 4096-row admission threshold is a soft limit under concurrent departures. Apply ingress rate limits and monitor repeated failures or exhausted capacity. Existing Identity login rows hold a digest of the external issuer and subject. No schema upgrade, management API, Scalar or Swagger UI contract change is needed.

## Account holder journey

1. Sign in at `/account` using local credentials. [Set up an authenticator](../043-ordinary-authenticators/verification.md#account-holder-journeys) first and save recovery codes separately. Choose **Manage external sign-in**. Check the destination before leaving the issuer.
2. Sign in at the provider yourself. On return, confirm **Link identity** with your current local password and a fresh local app code. Only do this on the original issuer. The change ends ordinary issuer sessions. Existing application grants, passkey and recovery codes remain. A lost response may mean the change already committed. Sign in locally and check the settings before trying again.
3. From `/account/sign-in`, choose **Use external sign-in**, authenticate at the provider and enter a fresh local app code. Complete the round trip in the same browser within five minutes and before token expiry. Only the latest pending app verification can succeed. This opens a 15-minute ordinary account session. Administrator rights, application grants and profile attributes never come from provider claims.
4. To disconnect, choose **Manage external sign-in**, then **Remove link** with the local password and a fresh app code. Removal works without contacting the provider and ends ordinary sessions. It leaves the upstream account intact. Local sign-out does not sign out of the upstream provider.

A matching email never joins accounts. A provider identity can belong to only one account, and each account can have one link. Remove the previous link before changing identities. If an app or password is lost, follow the [credential loss guide](../../docs/operations/credential-loss.md). External proof cannot replace a password for app recovery or management. Password reset preserves the link and app requirement. Reassess any suspected provider compromise independently.

## Disablement and rotation

To stop new federation attempts, disable the feature on every replica. Local methods remain available. Existing sessions and persisted links require separate containment if compromised. Coordinate key changes across all replicas, allowing active interactions to finish or expire before restarting with new material. A changed trust relationship can invalidate in-flight confirmations. Links remain keyed by exact issuer and subject. Never repoint a trusted issuer name to a different subject namespace. If switching issuers, existing holders must remove their old link using local proof and explicitly link the new identity.

## Verification scope

The controlled issuer uses isolated HTTPS loopback listeners and disposable signing material in the Aspire administrator test harness. Deployment configuration has no switch to accept loopback. No live third-party provider, user credentials or production network change is involved.

| Scenario | Regression evidence |
| --- | --- |
| F01 | [FederationPolicyTests](../../tests/backend/IdentityPlatform.Host.Tests/Features/Accounts/FederationPolicyTests.cs) covers disabled configuration, endpoint substitution, key separation, exact subjects and protected review expiry. [FederationHttpTests](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/FederationHttpTests.cs) exercises wrong issuer, audience, nonce, signature, expiry, duplicate issuer and state replay. |
| F02 | [FederationHttpTests](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/FederationHttpTests.cs) exercises failed local proofs, audit rollback, unchanged prior access and competing ownership. [FederationBrowserTests](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/FederationBrowserTests.cs) checks persisted removal. |
| F03 | The HTTP journey covers email and case collisions, transferred confirmation, recovery isolation, fresh local app verification, issuer session and replay rejection. Existing [ordinary session tests](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/OrdinarySessionAdmissionTests.cs) cover the shared account restrictions. |
| F04 | [ExternalProvider](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/ExternalProvider.cs) enforces exact callback, code, S256, nonce and client authentication. The browser journey checks keyboard navigation, both themes, narrow reflow and automated accessibility. |

Architecture review identified the native store selection boundary, cross-site cookie handling and strict callback issuer validation. Security review led to separate app proof, browser-bound reviews, a shared original deadline and registration-bound protection. UI review separated sign-in from management even with a live session, kept cancellation local and clarified removal. Test review added audit and proof failures, collision, expiry, signature and persisted removal checks.

Relevant [ASVS 5.0.0](../../docs/assurance/asvs-5.0.0.csv) controls include V6.8.1, V6.8.2, V6.8.4, V10.2.1–3, V10.5.1–4 and V13.2.4. No certification, assurance level or independent assessment is claimed. Manual screen-reader and real provider interoperability review remain deployment work.

## Local checks

Used .NET SDK 10.0.405 with runtime 10.0.16. Locked restore and solution build succeeded. The host suite passed 2,499 cases during development. The final targeted policy run passed all 10 cases. All five architecture tests, seven test-selection suites (71 cases), code-quality checks and added documentation links passed. The administrator inventory matched all 3,259 native test records. Initial integration runs exposed a mismatch between private OpenIddict timestamps and public ID token dates. The issuer now checks integral public dates and enforces the original state and token deadline through confirmation.

```sh
dotnet restore --locked-mode
dotnet build --no-restore
dotnet run --project tests/backend/IdentityPlatform.Host.Tests --no-build --no-restore --
dotnet run --project tests/architecture/IdentityPlatform.Architecture.Tests --no-build --no-restore --
python3 scripts/check_code_quality.py
```

For a focused integration run, use the repository's trusted development certificate and browser prerequisites, then run the following from the repository root.

```sh
dotnet run --project tests/aspire/IdentityPlatform.Administrator.Tests --no-build --no-restore -- --filter-class '*FederationHttpTests' --filter-class '*FederationBrowserTests'
```

The local focused run passed all six cases without skips on PostgreSQL and SQL Server, including Chromium on both. Each profile exercised two HTTP scenarios and one browser journey. These checks included competing link ownership, matching email with a case-distinct subject, rejection of transferred reviews, audit rollback, rejected provider proofs and persisted removal. The hosted workflow separately checks the complete browser and database matrix.

## Hosted acceptance

[PR #217](https://github.com/mosesparadise/OpenIdentityAdmin/pull/217) merged as `232d9d3` on 14 December 2026. [Verify foundation](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49181191085) passed all 149 jobs on the first attempt for final head `703c9fd49a76f86aea5274b046ae5ff0c55caaec`. Earlier revisions required import cleanup. Git confirmed the merge tree matched the tested revision.

| Account suites | HTTP | Chromium | WebKit |
| --- | --- | --- | --- |
| PostgreSQL | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49181191085/job/151294429217) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49181191085/job/151294481446) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49181191085/job/151294481535) |
| SQL Server | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49181191085/job/151294429171) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49181191085/job/151294481455) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49181191085/job/151294481574) |

The [unit checks](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49181191085/job/151294428981), [per-module coverage](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49181191085/job/151308461249) and [final acceptance gate](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49181191085/job/151309689721) passed. The controlled provider verifies the fixed registration contract. Interoperability with any particular operator's provider must still be checked before enabling it.
