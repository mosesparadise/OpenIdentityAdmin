# Ordinary passkeys

The [owner decision](../../docs/approval.md) requires an enrolled authenticator app before setting up a passkey. Continue the [ordinary account boundary](../040-ordinary-issuer-session/spec.md) and [two-step fallback](../043-ordinary-authenticators/spec.md). Administrator credentials, application SSO and recovery after total loss are separate.

| Journey | Acceptance |
| --- | --- |
| PK-01 · FR-07/12 | An eligible signed-in owner with an authenticator app registers a discoverable, user-verified passkey with a current password and fresh app code. An incomplete setup creates no credential. |
| PK-02 · FR-07, NFR-05/08 | A passkey with device verification signs in without a password. Verify challenge, exact HTTPS origin, RP ID, user verification and current eligible owner. Issue only the existing 15-minute ordinary session. Reject stale or replayed proof across replicas, including zero counters. Preserve manual password plus app sign-in. |
| PK-03 · FR-07/12 | With a signed-in session, current password and fresh app code, replace the registered passkey atomically or explicitly remove it. End issuer sessions and pending proofs on change. Retain app recovery codes and the existing grant policy. A lost passkey alone cannot lock out the owner. |
| PK-04 · FR-19, NFR-01/09/10 | Bound inputs, protect antiforgery and private material, audit changes atomically, maintain keyboard and theme accessibility. Report browser capability limits accurately. |

[Plan](plan.md) · [Tasks](tasks.md) · [Checklist](checklists/requirements.md) · [Verification](verification.md)
