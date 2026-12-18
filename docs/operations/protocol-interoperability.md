# Managed issuer interoperability

Use the exact configured HTTPS issuer, including its trailing slash. Fetch its OpenID configuration, compare the returned issuer exactly, and validate each endpoint against the expected HTTPS origin before sending credentials. These tables describe the internal managed host with the fixed administrator profile. The standalone first-party pilot exposes a smaller surface. Existing registration, scope assignments, account eligibility and current consent constrain every issuance.

## Endpoint matrix

| Path | Input | Successful result and local error behavior |
| --- | --- | --- |
| `/.well-known/openid-configuration` and `/.well-known/oauth-authorization-server` | GET | JSON metadata. Other methods receive 405 with Allow GET. |
| `/connect/jwks` | GET | Public RSA signing keys with unique key identifiers. Other methods receive 405. Reject unknown keys and never treat a published key as proof of issuer or audience. |
| `/connect/authorize` | Managed browser GET, or the client-specific pushed request reference | Code and state through the exact validated query callback. Invalid untrusted input fails locally. No implicit, hybrid or form_post responses. |
| `/connect/par` | Form POST, administrator RS256 assertion or eligible shared-secret web client using Basic | Short-lived request URI. No public-client PAR. A required-PAR registration cannot switch to a direct authorization request. |
| `/connect/token` | Form POST with the grant-specific authentication below | OAuth JSON. Malformed framing yields invalid_request. Invalid or replayed codes cannot mint new authority. |
| `/connect/device` | Form POST, public device client identifier and scope | Short-lived device and user codes plus verification details. Poll the token endpoint at the prescribed interval. |
| `/connect/verify` | Browser GET | Local redirect to the issuer's user-code UI. Submit decisions on the protected issuer page. Direct POST to this route is rejected. |
| `/connect/userinfo` | GET or bodyless POST with a single Authorization bearer token | Current scoped JSON, or an empty bearer challenge. [Claim and Origin rules](managed-userinfo.md). |
| `/connect/introspect` | Form POST, dedicated API audience credential with Basic | [Active access for this audience](managed-introspection.md) or an inactive result. No cross-audience disclosure. |
| `/connect/revoke` | Form POST, exact presenter with Basic, RS256 assertion or approved public-client binding | [Revocation rules](managed-revocation.md). A successful response alone reveals no token existence. |
| `/connect/end-session` | GET or form POST for review, then protected issuer POST | [Explicit logout](managed-logout.md). Follow discovery. The earlier design path `/connect/logout` is not the shipped route. |

Form means `application/x-www-form-urlencoded`. JSON input cannot substitute for it. Do not replay an ambiguous exchange or sign-out. Callback state, authorization codes, hints and token values must stay out of diagnostics.

## Grants and claims

| Grant | Eligible clients | Authority and evidence |
| --- | --- | --- |
| authorization_code | Confidential web with Basic or registered private_key_jwt, public native or browser with their registered binding, fixed administrator BFF with its private key | Require S256. ManagedJourneyTests, KeyedWebJourneyTests, NativeClientJourneyTests and BrowserClientJourneyTests cover client-specific requests. The administrator's PAR and session requirements remain independent. |
| client_credentials | Confidential service using Basic or private_key_jwt | Machine subject and assigned API audience. MachineClientJourneyTests and KeyedMachineJourneyTests exercise both methods. No user identity or UserInfo grant. |
| urn:ietf:params:oauth:grant-type:device_code | Registered public device | Issue only after user approval, live polling and one-time redemption. PublicDeviceJourneyTests covers the user-code and polling paths. |
| refresh_token | Separately enabled managed offline profile with eligible confidential client and offline consent | ManagedOfflineTests covers rotation, reuse and denial. Both refresh_token and offline_access are absent by default. |

The token endpoint lists the union of supported client authentication methods. The issuer accepts RS256 for private_key_jwt. Client secrets in the form body and the password grant are disabled. The advertised scopes cover fixed issuer capabilities. Application-specific catalogue assignments remain private. ID tokens carry protocol bindings and the subject. Administrator identity tokens additionally carry sid and amr. Email and email_verified require the approved disclosure and current consent. Compare the UserInfo subject to the ID token subject. Never infer claim entitlement or an administrator role from discovery.

## Network boundaries

The managed test host terminates TLS directly. Tests send Forwarded and X-Forwarded host, address and scheme values and check canonical issuer metadata and local rate denial. A deployment proxy must strip untrusted headers, authenticate its upstream boundary and prove the resulting issuer, callbacks, cookies and addresses through the deployed topology. No trusted proxy is activated by these checks.

Account, protocol and well-known paths share the existing per-process ceiling of 600 admissions per minute and 16 concurrent requests, with no waiting queue. Exhaustion returns a local, non-cacheable 429. Pause before initiating new work. A rejection on one node establishes no shared budget across replicas. At full sustained utilization two such windows allow at most 20 admissions per second on average, including traffic other than token exchange. This configuration cannot demonstrate the NFR-04 target of 50 token exchanges per second. Distributed controls, capacity sizing and load measurement remain release work.
