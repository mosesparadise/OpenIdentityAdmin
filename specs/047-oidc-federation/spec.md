# Operator-configured federation

[FR-07/14/24](../../docs/approved-v0.2/00-prd.md) · [M05-D](../../docs/roadmap.md) · [Protocol risks](../../docs/approved-v0.2/03-protocol-security.md)

| Journey | Acceptance |
| --- | --- |
| F01 · FR-14, NFR-01/08 | An operator can enable one fixed HTTPS issuer. Default off. Only the configured authorization and token destinations are reachable. Require code, PKCE, issuer, audience, nonce, time, signature and single-use browser-bound state. |
| F02 · FR-07/12/14 | An ordinary holder can link or remove one provider identity after signing in and explicitly proving current local credentials. Never join on email, provision a user, transfer another user's link, or import provider privileges. Changes end issuer sessions with atomic audit. |
| F03 · FR-07/14 | External sign-in only replaces the password step for an existing link. Require the local app. Issue only an ordinary account session. Deny stale proof, recovery substitution, disabled, privileged and closed accounts. |
| F04 · FR-17/18/19/24, NFR-02 | Exercise cross-site browser journeys with a synthetic HTTPS issuer, both databases, error paths and accessible localized account pages. |

The provider is a single factor. Use the same authenticator prerequisite as passkeys. Administrator federation, dynamic provider registration, application sign-in and automatic provisioning are outside this increment.

[Plan](plan.md) · [Tasks](tasks.md) · [Verification](verification.md)
