# Ordinary application refresh

**16 December 2026 · M06-B · 050-ordinary-refresh**

[Release requirements](../../docs/approved-v0.2/00-prd.md) include refresh. [Prior decisions](../../docs/approval.md) reserve activation. The owner approved [A-012](../../docs/amendments/A-012-ordinary-refresh.md) for internal development on 16 December 2026. Keep issuance disabled until all prerequisites pass.

## Default profile scenarios and testing

1. **P1 · Connect an application.** An operator registers an ordinary confidential web client. The issuer advertises code sign-in. A request for offline access cannot start an interaction or change the registration.
2. **P1 · Remember a decision.** An account holder allows sign-in and chooses to remember it. Even an explicit prompt on a later request cannot silently add offline access. The original remembered grant still works after fresh authentication.
3. **P1 · Use a short-lived credential.** After approval the client receives only the reviewed scope and bounded identity and access credentials. Submitting an existing credential for renewal cannot extend its deadline.
4. **P1 · Complete sign-in once.** A client that accidentally submits a fresh code as a refresh token gets no credentials. The original code remains usable for its intended exchange.
5. **P1 · Handle repeated requests.** Two renewal attempts submitted together using an access token cannot create a new family, revoke a good grant or renew either credential. Actual code replay retains its existing, separate revocation behavior.

## Requirements

| ID | Existing obligation | Coverage |
| --- | --- | --- |
| OR01 · FR-02/09 | Discovery and authorization agree on available capabilities. | Managed HTTPS discovery and initial authorization |
| OR02 · FR-04/08 | Remembering sign-in grants no offline authority. | Protected consent, attempted escalation and subsequent sign-in |
| OR03 · FR-04/09 | Bound both credentials by the original decision and five-minute cap. | Signed timestamps, exact scopes, native storage and response |
| OR04 · FR-09/12 | Preserve the original code and audit on the wrong grant. | Request with client credentials followed by successful S256 exchange |
| OR05 · FR-09/10/12, NFR-02/05 | Keep rejected renewals side-effect free and distinguish actual replay. | Two requests, independent store observations, UserInfo and original replay tests |

The subject, application, consent decision, authorization and individual credentials have separate lifetimes. A remembered decision can authorize a new interactive sign-in. It cannot act as a renewable credential.

## Success criteria

All five default-profile controls run on both real providers. Each of those rejected renewal requests releases zero credentials and changes zero grant, token or interaction records. Confirmed replay under the opted-in profile must instead revoke the affected family. Valid exchanges still succeed and remain limited to 300 seconds. The hosted gate must accept the full matrix.

## Assumptions

Use existing disposable client registrations and the managed issuer. Keep administrator sessions, managed sign-in exceptions, device flow, browser-only clients and the pilot unchanged. [Plan](plan.md) · [Tasks](tasks.md) · [Evidence](verification.md)

## Approved implementation

OR06 reserves the authority and initializes a disabled policy for confidential web applications. Only PlatformAdministrator receives the dedicated permission. Previous receipts retain their exact identity. No upgrade may infer offline access from explicit, remembered, first-party or external sign-in. New registrations and clones start independently disabled.

OR07 through OR11 cover the five [implementation stages](plan.md#implementation-boundaries-for-review). Operator review cannot replace the account holder’s explicit decision. Require personal withdrawal and complete two-provider acceptance before enabling ordinary refresh. Existing administrator sessions and the set of eligible subjects stay unchanged.

## Opted-in scenarios

| Requirement | Observable outcome |
| --- | --- |
| OR07 · FR-02/06/11/12 | A freshly authenticated PlatformAdministrator reviews the exact confidential web registration, then confirms or withdraws the separate decision. The additive v1 access-policy operations reject stale state and incomplete authority. Existing consent-policy operations keep their original permission and vocabulary. |
| OR08 · FR-07/08/19 | The account holder sees an exact end time, can cancel, sign in once, approve offline access or later withdraw a single approval. No OAuth credentials reach the admin UI. |
| OR09 · FR-04/09 | Renewal outlives the short interaction. It rechecks current authority, recomputes disclosure and permits only monotonic reduction through the original deadline. |
| OR10 · FR-09/12 | One authenticated exchange consumes the predecessor durably. The successor, reduced scope and audit commit together before output. Recovery after uncertainty requires fresh approval. |
| OR11 · FR-09/10, NFR-05 | Authenticated reuse blocks the affected family and revokes the native authorization and linked credentials across issuers. Unrelated families keep working. |

See [operator recovery](../../docs/operations/administrator-accounts.md#managed-offline-access). Hosted evidence and independent release decisions remain separate.
