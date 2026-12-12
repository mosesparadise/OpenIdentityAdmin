# Ordinary issuer account session delivery plan

## Activation and browser behavior

The enabled ordinary recovery issuer hosts three fixed routes. A GET to `/account` requires the dedicated host-only browser cookie. The sign-in and sign-out forms at `/account/sign-in` and `/account/sign-out` accept same-origin antiforgery-protected submissions. The shared Razor shell supplies the theme and keyboard navigation. The ordinary credential never establishes an ASP.NET default principal. Each recovery action still checks the user's password. Existing deployments that enable the ordinary recovery pages also enable these account pages.

## State and operations

Store the exact subject, native security stamp, authentication time and fixed deadline in a purpose-distinguished local session. Protect the handle and the logout confirmation with separate Data Protection purposes using the issuer's shared key ring. A new sign-in replaces the previously presented ordinary session. Recheck current eligibility whenever reading the account page. Keep admission, replacement and audit atomic under the authoritative governance lock. Ordinary logout targets one record and commits its audit with the change.

The server enforces 900 seconds from issuance. Shared admission has one persistent window per deployed issuer database, keyed by the server, covering known and unknown names on every instance. The default is 120 attempts per 60 seconds, configurable from 1 to 600 through `OrdinarySession:AttemptsPerMinute`. Both ordinary sign-in and fresh password verification at recovery settings charge this window before account lookup. Commit each charge independently. Reject excess submissions with the form’s usual credential failure and leave native failure counts, sessions and queued mail untouched. Viewing the account and redeeming an emailed proof do not verify a current password and do not charge this window. Native per-account lockout and the existing per-process request bounds also apply. At most 65,536 retained ordinary sessions may exist. The worker expires ended rows after `OrdinarySession:RetentionDays` (default 30, range 1 through 3650). Release session capacity through bounded cleanup. Preserve historical protocol and administrator state.

## Verification

| Requirement | Evidence to collect |
| --- | --- |
| OS-01 and OS-02 | Native credential and lockout tests, shared-window boundary on both databases, protected identity rejection, failure-response and CSRF checks. |
| OS-03 and OS-04 | Two-instance issuer requests, independent cookie jars, original deadline, replacement and stale confirmation, reset/disable/deletion invalidation, transactional failure, migration and retention checks. |
| OS-05 | Retained Chromium and WebKit Accounts journey, keyboard submission/cancellation, fresh recovery proof, light and dark captures, 320-pixel reflow, automated accessibility checks. Record separate human accessibility and visual review. |

The runtime PR uses the existing full verification workflow, including coverage and contract compatibility. Release evidence continues to track A-009 and independent manual review.
