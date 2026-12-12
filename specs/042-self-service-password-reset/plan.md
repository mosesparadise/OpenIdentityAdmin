# Self-service reset plan

## SR-01 through SR-04

Enable the two fixed HTTPS issuer forms and the mail worker separately from registration. Configure one canonical issuer and one protected reset key on all participating processes. Derive issuer-specific keys for binding and coalescing. Add a self-service marker to the existing subject-owned recovery request, two independent admission windows and a short-lived record of keyed subject and address fingerprints. Preserve the registration windows and existing mail purposes. Apply the same migration and downgrade protections to PostgreSQL and SQL Server.

Both new forms charge their own shared window before looking up any account or code. Queue mail and audit under the existing governance and profile locks. Check the exact owner and unshared address again before dispatch and redemption. Never expose the outcome of a lookup to the visitor. Sweep expired fingerprints even during suspension.

## SR-05 and SR-06

Serialize account changes, administrator requests and public redemption. Administrator initiation replaces a public generation in its existing transaction. Reuse the native password manager, audit and revocation transaction. Require explicit sign-in afterwards. Keep the issuer shell, localized copy, keyboard focus, error announcement and password-manager support.

## Verification

Use real HTTPS issuer instances, controlled SMTP, PostgreSQL and SQL Server. Verify disabled routes, retry and rollback, administrator priority, eligibility changes, lockout, limits, expiry, purpose separation and concurrent submission. Exercise Chromium and WebKit, the existing application contracts and per-module coverage. [Accepted scenarios](spec.md#success-criteria) · [Delivery tasks](tasks.md)
