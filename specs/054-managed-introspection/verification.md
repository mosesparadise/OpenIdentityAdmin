# Managed API introspection verification

## FR-09 · Acceptance evidence

| Task | Controls and executable evidence |
| --- | --- |
| IN01 | IntrospectionRegistrationTests checks explicit operation selection, duplicate, malformed and oversized input, and expiry equality. MachineClientJourneyTests uses the bounded input and actual provisioning writer, checks a resource with no scope reference, rotates while paused, rejects a stale revision and previous secret, then disables the credential. |
| IN02 | IntrospectionEvidence drives discovery and a separate HTTPS client without cookies or redirects. Missing, wrong and ordinary machine credentials fail even on unknown input. Repeated parameters, alternate credentials and oversized fields are rejected. Verify the exact JSON fields, Basic challenge, no-store, and no location or cookie. |
| IN03 | ManagedConsentHttpTests checks only the approved API resource, with and without email consent. ManagedUserInfoDenialTests checks current token, authorization and account invalidation with a positive control before each change. PublicDeviceJourneyTests covers device consent with and without an API scope. ManagedOfflineTests verifies that inspecting a refresh token leaves it redeemable, then checks narrowing, prior access denial and API-only access without UserInfo. |
| IN04 | MachineClientJourneyTests checks separate resources for the same service, lifecycle and unchanged inactive responses. KeyedMachineJourneyTests verifies the genuine signed-client path before and after key replacement. MachineTokenReferences binds the client revision alongside original catalogue identities. |
| IN05 · NFR-02 / NFR-08 | The above HTTPS cases exercise real PostgreSQL and SQL Server, including native discovery, Basic authentication, product authority and final response formatting. Use the exact final PR head for hosted scope, mutation, coverage, browser and packaging evidence. See the [operator procedure](../../docs/operations/managed-introspection.md). |

## Review and regression decisions

- Architecture review identified the need to isolate introspection from issuance and redemption dispatch. The issuer uses native endpoint processing and an owned serializing transaction. Response capture checks the exact formatted fields before commit. The publication deadline includes both caller expiry and active authority.
- Security and API review led to separate administrative and runtime eligibility while a resource is paused, retention of the catalogue reference even without scopes, access-token-only validation and refusal to revive older machine tokens. The API never receives profile claims or another resource's scopes. There is no change to management OpenAPI, Scalar or Swagger UI.
- Test review identified offline narrowing and the distinction between access and UserInfo. The ordinary UserInfo path still requires OpenID. A two-provider regression exposed an extra account lock increment during final verification. The final check verifies the original locked human snapshot instead of reacquiring it.

## Local results

The solution build and static checks passed with zero warnings and errors. The three static-analysis negative controls were rejected. Both IntrospectionRegistrationTests cases and all 28 selected issuer tests passed. The issuer run included both providers for each of the six test methods identified above. The operator tests exercised selection, input and the real writer in the issuer fixtures. An external deployment was not invoked.

## Scope

Only dedicated confidential audience registrations can use the endpoint. Existing managed applications gain no introspection permission. Machine tokens from before this version need fresh issuance for online checks. The local checks use synthetic data, .NET SDK 10.0.405 and the isolated provider fixtures. No production deployment, public certification or performance claim is included.
