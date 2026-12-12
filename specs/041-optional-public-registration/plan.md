# Optional registration delivery plan

## Issuer and worker

Opt in on each issuer and mail worker. Require ordinary recovery, a configured issuer and the existing controlled SMTP transport. Give registration a dedicated shared secret. Bind encrypted pending work to the issuer and request. Accept the email alone at `/account/register` and a code, username and password at `/account/register/complete`. Both pages use the same antiforgery protections and shell as ordinary sign-in. Registration ends at a link to sign-in.

## Storage and decision order

Migrate both platform databases with an independent short-lived queue and fixed admission windows. Keep the normalized recipient index keyed. Charge each operation before validation. Serialize public creation with the same profile and governance locks used for account changes. Check availability under that lock, use the native Identity manager and save the audit in the same transaction. Delete the challenge on success. Run expiry cleanup even when mail is disabled.

## Verification

T003 covers REG-01/02/04/05 through native migrations, configuration, real SMTP delivery, faults, shared budgets and expiry. T004 covers REG-03/06 through the real issuer, concurrent completion and independent browser contexts. Use PostgreSQL and SQL Server for each, plus Chromium and WebKit for Accounts. T005 records hosted results, the contract and module coverage gates and separate manual checks. [Acceptance cases](spec.md#success-criteria)
