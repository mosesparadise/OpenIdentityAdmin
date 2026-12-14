# Managed consent verification and operation

## Operator guide

Drain all old issuers before enabling this version. Run the one-shot Migrator with schema credentials once. PostgreSQL adds 20261214131734_RememberedConsent and SQL Server adds 20261214131759_RememberedConsent. Each adds one nullable column to ManagedLoginInteraction. Existing grants and existing interactions retain their previous semantics. Use matching application, worker and issuer versions. An old issuer cannot enforce the new permanent grant link. Both down migrations refuse to remove a populated link. Prefer a forward fix. Never clear links to force a downgrade.

**Allow sign-in** covers this request. **Allow and remember** saves approval for this account and the exact application policy across devices. Cancellation denies the current request. Neither cancellation nor one-time approval clears an earlier remembered choice. Revoke application grants through the existing administrator workflow. User-owned grant management is tracked in M06-C. New grants count against existing managed authorization capacity. UI verification for devices stays one-time.

The approved client can request login, consent, both, or neither. The managed profile always requires fresh password and app proof. A zero maximum age asks for one new login. A positive limit includes review time. The ID token includes numeric auth_time only for maximum-age requests. The private grant identifier has no public claim destination. Silent requests cannot use an account-page session or a remembered decision to skip authentication.

## Verification map

| Controls | Evidence |
| --- | --- |
| C01–C03 | ManagedDemandTests, ManagedProfileTests and ManagedFreshnessTests cover bounded native request handling, validated callbacks, no artifacts on silent denial, cache overlays, authentication time and expiry. |
| C04–C06 | ManagedRememberedTests exercises exact approval, additional scopes, forced consent, independent code families and current revocation. ApplicationScopeBrowserTests covers keyboard approval, cancellation, remembering and automatic continuation. |
| C06 | BrowserAuditMigrationTests and DeviceKeyUpgradeTests verify provider schema history and populated upgrade projections. |

## Review

Architecture review identified the unique authorization index and UserInfo lookup. Keep an independent code family for each login. Security review identified stale proof at Remember and an MFA form redirect across origins. Check age before saving approval and use the issuer's local continuation link. Test and accessibility review identified the need for real repeat browser coverage and preserved explicit decision labels.
