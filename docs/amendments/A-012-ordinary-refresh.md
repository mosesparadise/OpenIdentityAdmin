# A-012 · When may an application keep access after sign-in?

**Proposed for internal development · 16 December 2026 · Awaiting owner decision**

[Release 1](../approved-v0.2/03-protocol-security.md#token-grant-responsibilities) includes rolling refresh. [The application decisions](../approval.md) keep activation separate. [A-011](A-011-managed-consent-trust.md) waives a sign-in prompt in limited circumstances. No current grant authorizes offline access.

An account holder should be able to let a reviewed web application continue using an approved service after the browser closes. The application would need its own current credentials and the latest refresh token. The holder could end access without changing their password.

“Ordinary” describes the client. Keep the existing managed sign-in eligibility for subjects. Today it requires administrator enrollment and current administrator authentication state. [Ordinary account-page authentication](../../specs/043-ordinary-authenticators/spec.md) does not qualify. A managed application still receives no administrative authority. Expanding sign-in to additional subjects requires a separate decision.

## Five recommended decisions

### 1 · Eligibility

Start with enabled confidential web applications using a secret or a registered signing key, exact HTTPS redirects, authorization code and S256. Require explicit consent mode. Default existing, new and cloned registrations to off. Reserve opt-in and withdrawal for PlatformAdministrator with a dedicated permission, recent MFA, versioned review and transactional audit.

A client editor cannot grant this access by editing scopes. Bind approval to the reviewed registration and credentials. After edits, rotation, disablement or withdrawal, require new review and a new user decision. Reject other client profiles, the pilot, the fixed administrator client, admin resources and sign-in exceptions.

### 2 · Offline consent

Require both `offline_access` and `prompt=consent` on the original sign-in request, fresh password and authenticator proof, and a separate affirmative choice. Show the app, information, service, exact end time and how to revoke.

Allow cancellation or sign-in without offline access. Return the actual scope. Neither remembering sign-in nor an administrator designation substitutes for this choice. Deny silent escalation without UI.

Make personal withdrawal available to the same enrolled administrators before enabling the feature, coordinating with [M06-C](../roadmap.md#milestone-006--consent-and-access-lifecycle-in-progress). Closing the browser or signing out of the separate account page leaves the approved grant active.

### 3 · Lifetimes and current authority

Cap each family at **eight hours from the original MFA** for currently eligible administrators, subject to shorter credential, account and client limits. The seven-day ordinary application ceiling is reserved for a future separately authorized non-administrator journey. Record the earliest deadline. Never extend it on refresh, configuration change or clock rollback. Deny at equality. Limit access and identity tokens to five minutes and the remaining family lifetime.

Recheck the dedicated offline grant, account status, authentication generation, MFA, client authentication, registration, authorization, consent, scopes and resources on every exchange. Preserve original authentication time and method. Rebuild only permitted current claims. Never copy admin claims.

Reject additional scopes and new or substituted audiences. Under [RFC 6749 §6](https://www.rfc-editor.org/rfc/rfc6749#section-6), a replacement refresh token retains the original refresh scope. Store a separate, monotonically decreasing authorization ceiling. A requested subset permanently narrows that ceiling, including claim destinations. Omitted scope uses only what remains. Remove a resource when its last API scope disappears. Return the effective scope. Removing offline access ends renewal without a replacement.

### 4 · Rotation

Create a distinct revocable authorization for each explicit offline approval. Keep its proof separate from the short-lived login interaction, remembered consent and account-page cookie. Store native identifiers and minimal bindings, never raw credentials in application records. Keep OpenIddict encryption and storage. Each successful renewal consumes exactly one token, issues at most one replacement and commits the new scope ceiling, audit and linked records before publication.

Consumption must survive a later issuance failure. A failed redemption or concurrency conflict blocks issuance even if a native handler continues. Recheck current authority and the consumed entry under the same lock ordering as revocation before committing. Failed generation or audit rolls back every successor. Clients serialize renewal and never retry a lost response. Require fresh interactive approval after uncertainty.

### 5 · Replay and concurrency

Use zero reuse leeway. Serialize authenticated renewals across hosts by family and re-read under lock.

On confirmed reuse revoke the entire affected authorization and all linked credentials, including a concurrent winner's successor. Persist revocation and audit even though the caller receives `invalid_grant`.

A wrong client, malformed input or wrong token type cannot revoke another grant. Keep unrelated families intact. Require recovery by fresh approval. A storage failure must block issuance. A failed revocation cannot be acknowledged as complete. Keep an unresolved family blocked pending reconciliation. Retain spent-token evidence through the replay window. No generic retries.

## Conditions before activation

- Implement the reviewed permission and an off-by-default migration on both providers. Test downgrade refusal, upgrade replay and configuration drift. Keep the management API, BFF contract, Swagger UI, Scalar and generated client aligned. Keep protocol traffic outside React.
- Follow the [delivery and verification plan](../../specs/050-ordinary-refresh/plan.md). Require two-host revocation within five seconds on platform-owned paths. External validators using only signed access tokens may accept them through expiration plus configured clock skew. Existing third-party sessions are independent.
- Preserve the separate [administrator refresh work](../../specs/016-administrator-refresh/spec.md). No production rollout, external certification, new public client profile or automatic conversion of existing approvals follows from this decision.
