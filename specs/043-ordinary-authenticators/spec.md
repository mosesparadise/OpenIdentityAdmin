# Ordinary-account authenticator app and recovery codes

The owner selected these three connected M05-C journeys on 12 December 2026. [FR-07](../../docs/approved-v0.2/00-prd.md) covers TOTP and recovery codes. Continue the [ordinary session boundary](../040-ordinary-issuer-session/spec.md) and the [self-service reset exclusion](../042-self-service-password-reset/spec.md). Passkeys, federation, privileged accounts and application SSO are separate.

| Journey | Acceptance |
| --- | --- |
| OA-01 · enrollment · FR-07, FR-12 | An eligible signed-in owner enters a setup key in an authenticator, confirms a current password and a fresh six-digit code. Only a verified setup commits. Show ten single-use recovery codes once and require a new sign-in. |
| OA-02 · two-step sign-in · FR-07, NFR-05/08 | For an enrolled owner, password success alone issues only a short-lived challenge. Only current password proof plus an unused app code can open the 15-minute account session. Recheck eligibility, lockout, subject, version, expiry and replay across replicas. |
| OA-03 · recovery and replacement · FR-07, FR-12 | An owner with the app can replace it or regenerate codes with fresh password and app proof. After losing the app, current password plus one recovery code authorizes a proven replacement only. Never issue a session for a recovery code. Replace all backup codes, end sessions, invalidate outstanding challenges and keep two-step verification enabled. No password-only downgrade or email fallback when both factors are lost. |
| OA-04 · assurance · FR-19, NFR-01/09/10 | Share password throttling and native lockout. Protect secrets, reject malformed forms and require antiforgery. Commit changes and sanitized audits together. Check responsive keyboard navigation and automated accessibility on both retained browsers. Keep manual and deferred browser checks separate. |

[Plan](plan.md) · [Tasks](tasks.md) · [Checklist](checklists/requirements.md) · [Operator guide and verification](verification.md)
