# Interface inventory

These are expected states to review for FR-19. A row records scope and does not assert automated or manual acceptance. Run `python3 scripts/check_interface_inventory.py` from the repository root to reconcile routes and the first set of issuer resources.

## Administrator workspace

React source lives under `src/frontend/IdentityPlatform.Admin.Ui/Features`. All protected screens need loading, signed-out, expired, unavailable, denied and successful observations. Collection review includes no matches, empty results and navigation. Mutations require validation, pending, success, conflict and lost-response states where applicable. The shell, overview and session use typed English resources with rendered and source checks. Application registration adds typed text for entry, profile selection, shared fields, local validation, pending states, confirmation and disclosure. The [creation register](../../specs/074-application-readiness/research.md) maps these states to implementation and tests. The [application list review](../../specs/076-interface-journeys/verification.md) covers pending filters, literal search, empty collections, paging, failure recovery and result focus. Application details keep credential disclosure separate from the keyboard-accessible integration example. The example distinguishes all eight profiles, including the push and browser steps for required PAR. Maintenance has separate checks.

| Surface | Route | Feature | Additional states to inspect |
| --- | --- | --- | --- |
| React | `/` | Shell and Session | Overview, anonymous, checking, elapsed, failure, retry |
| React | `/session` | Session | Current details, cleared identity, retry, logout choices |
| React | `/applications` | Applications | Search, eight registration profiles, correction, interrupted and confirmed submissions, one-time disclosure, edit, replacement, clone, status, revocation and retirement |
| React | `/retired-applications` | Applications | Retained history and cleanup |
| React | `/scopes` | Catalogue | Assignment, blocked deletion and resumable work |
| React | `/audiences` | Catalogue | Assignment, dependency and deletion |
| React | `/users` | Users | Profile, lockout, recovery, disablement and deletion |
| React | `/roles` | Roles | Creation, permission assignment and last administrator |
| React | `/grants` | Access | Session, authorization and token revocation |
| React | `/audit` | Audit | Journal selection, search and restricted evidence |
| React | `/configuration-health` | ConfigurationHealth | Stale, interrupted, resolved and confirmed recheck |
| React | `/key-inventory` | KeyInventory | Missing, expiring, retained and revoked visibility |

## Issuer account pages

Routes come from AuthServer Features/Accounts. Availability depends on the selected host profile. The text column describes the page itself. AccountText indicates the seven pages checked with the common layout and two shared administrator controls. The pilot page model resolves its validation messages through the same resources. Existing passkey links keep their dedicated localizer. Partial indicates some localizer usage and Inline indicates no page-level localizer declaration. Review the remaining 32 pages and their shared controls individually.

See the [reproduction and manual review procedure](../../specs/073-interface-readiness/quickstart.md). The [registration review](../../specs/074-application-readiness/review.md) tracks human timing, assistive technology, approved baselines and open browser evidence.

| Surface | Route | Razor source | Text coverage | States to inspect |
| --- | --- | --- | --- | --- |
| Razor | `/account/administrator/security/passkeys` | `AdministratorPasskeys/Manage.cshtml` | Partial | Enrollment, verified sign-in, unsupported browser and removal |
| Razor | `/account/administrator/passkey` | `AdministratorPasskeys/SignIn.cshtml` | Partial | Enrollment, verified sign-in, unsupported browser and removal |
| Razor | `/account/recovery-codes` | `Authenticator/Codes.cshtml` | Partial | Enrollment, challenge, recovery and one-time codes |
| Razor | `/account/authenticator` | `Authenticator/Manage.cshtml` | Partial | Enrollment, challenge, recovery and one-time codes |
| Razor | `/account/recover-authenticator` | `Authenticator/Recover.cshtml` | Partial | Enrollment, challenge, recovery and one-time codes |
| Razor | `/account/verify` | `Authenticator/Verify.cshtml` | Partial | Enrollment, challenge, recovery and one-time codes |
| Razor | `/account/administrator/browser/login` | `Browser/Login.cshtml` | AccountText | Application sign-in, interaction expiry and generic denial |
| Razor | `/account/administrator/browser/mfa` | `Browser/Mfa.cshtml` | AccountText | Application sign-in, interaction expiry and generic denial |
| Razor | `/account/device` | `Devices/Index.cshtml` | Inline | User code, consent, denial and expiration |
| Razor | `/account/administrator/enrollment` | `Enrollment/Index.cshtml` | AccountText | Credentials, setup seed, code verification and single-view codes |
| Razor | `/account/external/callback` | `Federation/Callback.cshtml` | Partial | Provider selection, callback failure and account review |
| Razor | `/account/external` | `Federation/Start.cshtml` | Partial | Provider selection, callback failure and account review |
| Razor | `/account/complete` | `Login/Complete.cshtml` | AccountText | Password, invalid request, expired interaction and continuation |
| Razor | `/account/login` | `Login/Index.cshtml` | AccountText | Password, invalid request, expired interaction and continuation |
| Razor | `/account/application/sign-in` | `ManagedApplications/Index.cshtml` | Inline | Managed application login and denied requests |
| Razor | `/account/administrator/mfa` | `Mfa/Index.cshtml` | AccountText | Direct administrator password, code, denial and restart |
| Razor | `/account/administrator/login` | `Mfa/Login.cshtml` | AccountText | Direct administrator password, code, denial and restart |
| Razor | `/account/recovery/confirm-address` | `OrdinaryRecovery/Confirm.cshtml` | Inline | Ownership, address confirmation, expired proof and reset |
| Razor | `/account/recovery/account` | `OrdinaryRecovery/Owner.cshtml` | Inline | Ownership, address confirmation, expired proof and reset |
| Razor | `/account/recovery/reset` | `OrdinaryRecovery/Reset.cshtml` | Inline | Ownership, address confirmation, expired proof and reset |
| Razor | `/account` | `OrdinarySession/Account.cshtml` | Partial | Sign-in, current account and logout |
| Razor | `/account/sign-in` | `OrdinarySession/SignIn.cshtml` | Partial | Sign-in, current account and logout |
| Razor | `/account/sign-out` | `OrdinarySession/SignOut.cshtml` | Partial | Sign-in, current account and logout |
| Razor | `/account/passkeys` | `Passkeys/Manage.cshtml` | Partial | Registration, sign-in, denial and unsupported browser |
| Razor | `/account/passkey` | `Passkeys/SignIn.cshtml` | Partial | Registration, sign-in, denial and unsupported browser |
| Razor | `/account/administrator/recovery` | `Recovery/Index.cshtml` | Partial | Administrator recovery and invalid proof |
| Razor | `/account/administrator/recovery/verify` | `Recovery/Verify.cshtml` | Inline | Administrator recovery and invalid proof |
| Razor | `/account/register/complete` | `Registration/Complete.cshtml` | Partial | Request, confirmation and expired link |
| Razor | `/account/register` | `Registration/Start.cshtml` | Partial | Request, confirmation and expired link |
| Razor | `/account/administrator/roles/permissions/confirm` | `RolePermissions/Confirm.cshtml` | Inline | Recent authentication and failed confirmation |
| Razor | `/account/administrator/security/replacement/confirm` | `Security/Confirm.cshtml` | Inline | Factor changes, revocation, codes and logout |
| Razor | `/account/administrator/security` | `Security/Index.cshtml` | Partial | Factor changes, revocation, codes and logout |
| Razor | `/account/administrator/logout` | `Security/Logout.cshtml` | Inline | Factor changes, revocation, codes and logout |
| Razor | `/account/administrator/security/recovery-codes/verify` | `Security/Regenerate.cshtml` | Inline | Factor changes, revocation, codes and logout |
| Razor | `/account/administrator/security/recovery-codes` | `Security/Regeneration.cshtml` | Inline | Factor changes, revocation, codes and logout |
| Razor | `/account/administrator/security/replacement/verify` | `Security/Replace.cshtml` | Inline | Factor changes, revocation, codes and logout |
| Razor | `/account/administrator/security/replacement` | `Security/Replacement.cshtml` | Partial | Factor changes, revocation, codes and logout |
| Razor | `/account/reset-password` | `SelfService/Change.cshtml` | Partial | Neutral request, expired token and successful reset |
| Razor | `/account/forgot-password` | `SelfService/Forgot.cshtml` | Partial | Neutral request, expired token and successful reset |
