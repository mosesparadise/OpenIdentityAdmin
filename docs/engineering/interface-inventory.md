# Interface inventory

These are expected states to review for FR-19. A row records scope and does not assert automated or manual acceptance. Run `python3 scripts/check_interface_inventory.py` from the repository root to reconcile routes and the issuer resources.

## Administrator workspace

React source lives under `src/frontend/IdentityPlatform.Admin.Ui/Features`. All protected screens need loading, signed-out, expired, unavailable, denied and successful observations. Collection review includes no matches, empty results and navigation. Mutations require validation, pending, success, conflict and lost-response states where applicable. The shell, overview and session use typed English resources with rendered and source checks. Application registration adds typed text for entry, profile selection, shared fields, local validation, pending states, confirmation and disclosure. The [creation register](../../specs/074-application-readiness/research.md) maps these states to implementation and tests. The [application list review](../../specs/076-interface-journeys/verification.md) covers pending filters, literal search, empty collections, paging, failure recovery and result focus. Application details keep credential disclosure separate from the keyboard-accessible integration example. The example distinguishes all eight profiles, including the push and browser steps for required PAR. Maintenance has separate checks.

### English resources

The 12 React routes share the shell and use feature-local `english.ts` files. The application list, editor details and editor and catalogue validation also use `listText.ts`, `detailsText.ts` and `validationText.ts`. The shell build escapes its no-script text into both administrator documents. Access view identifiers select fixed endpoints independently of translated labels.

Run `python3 scripts/verify_admin_ui.py` after rebuilding the UI. The [text check](../../src/frontend/IdentityPlatform.Admin.Ui/tooling/check-workspace-text.mjs) walks the entry point, components and feature code for visible JSX literals and common sentence forms in adapters and callbacks. Review dynamic expressions and shorter strings manually. Internal exceptions, protocol values, identifiers and record data are separate from interface copy.

The Razor inventory below includes shared views and checks each referenced resource family. Login renders a localized model error. Other denial markers select resource text in the views. The inventory excludes standalone HTTP responses such as issuer and BFF login and logout boundary documents, request guard errors and the shared browser document. Those need separate review before claiming product-wide language coverage.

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

Routes come from AuthServer Features/Accounts. Availability depends on the selected host profile. The text column names the neutral English resources for each page. The [inventory check](../../scripts/check_interface_inventory.py) verifies all 39 pages, the shared layout and six partials. The pilot model uses AccountText for errors. Provider names, public client details, dates, scope identifiers and other request-specific values remain separate from translated labels.

See the [reproduction and manual review procedure](../../specs/073-interface-readiness/quickstart.md). The [registration review](../../specs/074-application-readiness/review.md) tracks human timing, assistive technology, approved baselines and open browser evidence.

| Surface | Route | Razor source | Text coverage | States to inspect |
| --- | --- | --- | --- | --- |
| Razor | `/account/administrator/security/passkeys` | `AdministratorPasskeys/Manage.cshtml` | Passkeys/PasskeyLoginModel | Enrollment, verified sign-in, unsupported browser and removal |
| Razor | `/account/administrator/passkey` | `AdministratorPasskeys/SignIn.cshtml` | Passkeys/PasskeyLoginModel | Enrollment, verified sign-in, unsupported browser and removal |
| Razor | `/account/recovery-codes` | `Authenticator/Codes.cshtml` | Authenticator/VerifyModel | Enrollment, challenge, recovery and one-time codes |
| Razor | `/account/authenticator` | `Authenticator/Manage.cshtml` | Authenticator/VerifyModel | Enrollment, challenge, recovery and one-time codes |
| Razor | `/account/recover-authenticator` | `Authenticator/Recover.cshtml` | Authenticator/VerifyModel | Enrollment, challenge, recovery and one-time codes |
| Razor | `/account/verify` | `Authenticator/Verify.cshtml` | Authenticator/VerifyModel | Enrollment, challenge, recovery and one-time codes |
| Razor | `/account/administrator/browser/login` | `Browser/Login.cshtml` | AccountText + Passkeys/PasskeyLoginModel | Application sign-in, interaction expiry and generic denial |
| Razor | `/account/administrator/browser/mfa` | `Browser/Mfa.cshtml` | AccountText | Application sign-in, interaction expiry and generic denial |
| Razor | `/account/device` | `Devices/Index.cshtml` | AccountText | User code, consent, denial and expiration |
| Razor | `/account/administrator/enrollment` | `Enrollment/Index.cshtml` | AccountText | Credentials, setup seed, code verification and single-view codes |
| Razor | `/account/external/callback` | `Federation/Callback.cshtml` | Federation/StartModel | Provider selection, callback failure and account review |
| Razor | `/account/external` | `Federation/Start.cshtml` | Federation/StartModel | Provider selection, callback failure and account review |
| Razor | `/account/complete` | `Login/Complete.cshtml` | AccountText | Password, invalid request, expired interaction and continuation |
| Razor | `/account/login` | `Login/Index.cshtml` | AccountText | Password, invalid request, expired interaction and continuation |
| Razor | `/account/application/sign-in` | `ManagedApplications/Index.cshtml` | AccountText | Managed application login and denied requests |
| Razor | `/account/administrator/mfa` | `Mfa/Index.cshtml` | AccountText | Direct administrator password, code, denial and restart |
| Razor | `/account/administrator/login` | `Mfa/Login.cshtml` | AccountText + Passkeys/PasskeyLoginModel | Direct administrator password, code, denial and restart |
| Razor | `/account/recovery/confirm-address` | `OrdinaryRecovery/Confirm.cshtml` | AccountText | Ownership, address confirmation, expired proof and reset |
| Razor | `/account/recovery/account` | `OrdinaryRecovery/Owner.cshtml` | AccountText | Ownership, address confirmation, expired proof and reset |
| Razor | `/account/recovery/reset` | `OrdinaryRecovery/Reset.cshtml` | AccountText | Ownership, address confirmation, expired proof and reset |
| Razor | `/account` | `OrdinarySession/Account.cshtml` | OrdinarySession/AccountModel | Sign-in, current account and logout |
| Razor | `/account/sign-in` | `OrdinarySession/SignIn.cshtml` | OrdinarySession/AccountModel | Sign-in, current account and logout |
| Razor | `/account/sign-out` | `OrdinarySession/SignOut.cshtml` | OrdinarySession/AccountModel | Sign-in, current account and logout |
| Razor | `/account/passkeys` | `Passkeys/Manage.cshtml` | Passkeys/PasskeyLoginModel | Registration, sign-in, denial and unsupported browser |
| Razor | `/account/passkey` | `Passkeys/SignIn.cshtml` | Passkeys/PasskeyLoginModel | Registration, sign-in, denial and unsupported browser |
| Razor | `/account/administrator/recovery` | `Recovery/Index.cshtml` | AccountText + Passkeys/PasskeyLoginModel | Administrator recovery and invalid proof |
| Razor | `/account/administrator/recovery/verify` | `Recovery/Verify.cshtml` | AccountText | Administrator recovery and invalid proof |
| Razor | `/account/register/complete` | `Registration/Complete.cshtml` | Registration/StartModel | Request, confirmation and expired link |
| Razor | `/account/register` | `Registration/Start.cshtml` | Registration/StartModel | Request, confirmation and expired link |
| Razor | `/account/administrator/roles/permissions/confirm` | `RolePermissions/Confirm.cshtml` | AccountText | Recent authentication and failed confirmation |
| Razor | `/account/administrator/security/replacement/confirm` | `Security/Confirm.cshtml` | AccountText | Factor changes, revocation, codes and logout |
| Razor | `/account/administrator/security` | `Security/Index.cshtml` | AccountText + Passkeys/PasskeyLoginModel | Factor changes, revocation, codes and logout |
| Razor | `/account/administrator/logout` | `Security/Logout.cshtml` | AccountText | Factor changes, revocation, codes and logout |
| Razor | `/account/administrator/security/recovery-codes/verify` | `Security/Regenerate.cshtml` | AccountText | Factor changes, revocation, codes and logout |
| Razor | `/account/administrator/security/recovery-codes` | `Security/Regeneration.cshtml` | AccountText | Factor changes, revocation, codes and logout |
| Razor | `/account/administrator/security/replacement/verify` | `Security/Replace.cshtml` | AccountText | Factor changes, revocation, codes and logout |
| Razor | `/account/administrator/security/replacement` | `Security/Replacement.cshtml` | AccountText + Passkeys/PasskeyLoginModel | Factor changes, revocation, codes and logout |
| Razor | `/account/reset-password` | `SelfService/Change.cshtml` | SelfService/ForgotModel | Neutral request, expired token and successful reset |
| Razor | `/account/forgot-password` | `SelfService/Forgot.cshtml` | SelfService/ForgotModel | Neutral request, expired token and successful reset |
