# Administrator passkeys

Continue [M05-C](../../docs/roadmap.md) under [FR-07](../../docs/approved-v0.2/00-prd.md). The owner accepted administrator enrollment, sign-in and secure replacement while retaining privileged MFA. Keep the existing authenticator prerequisite. Administrator bootstrap, delegated access, external federation and a total-loss override are outside this change.

| Journey | Acceptance |
| --- | --- |
| AP-01 · FR-07/12 | A signed-in, active administrator can register one discoverable passkey after a current password and unused app code. Require exact origin, RP ID and user verification. An interrupted setup leaves no new authority. |
| AP-02 · FR-07/11, NFR-05/08 | Device verification with the registered key opens an administrator session, either standalone or bound to the original administrator application request. Preserve lockout, freshness, issuance limits and permission checks. Reject replay across replicas, even at zero counter. Represent only the actual methods used. Keep the password and app route. |
| AP-03 · FR-07/12 | Require the same current authority and fresh proofs for atomic replacement and explicit removal. Invalidate prior sessions and pending logins on change. An app replacement or recovery retires the associated administrator passkey. A recovery code alone never authorizes a new key. |
| AP-04 · FR-17/18/19, NFR-01/02/09/10 | Bound and protect forms, expire challenges, audit changes atomically, preserve the no-script fallback, keyboard, theme and accessible error handling. Verify schema and behavior on both providers. |

[Plan](plan.md) · [Tasks](tasks.md) · [Verification](verification.md)
