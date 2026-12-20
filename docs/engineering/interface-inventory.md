# Interface inventory

These are expected states to review for FR-19. A row records scope and does not assert automated or manual acceptance. Run `python3 scripts/check_interface_inventory.py` from the repository root to reconcile routes.

## Administrator workspace

React source lives under `src/frontend/IdentityPlatform.Admin.Ui/Features`. All protected screens need loading, signed-out, expired, unavailable, denied and successful observations. Collection review includes no matches, empty results and navigation. Mutations require validation, pending, success, conflict and lost-response states where applicable. The shell and session are the first English resource group. All management workspaces retain a separate content review.

| Surface | Route | Feature | Additional states to inspect |
| --- | --- | --- | --- |
| React | `/` | Shell and Session | Overview, anonymous, checking, elapsed, failure, retry |
| React | `/session` | Session | Current details, cleared identity, retry, logout choices |
| React | `/applications` | Applications | Registration, edit, one-time disclosure, revocation and retirement |
| React | `/retired-applications` | Applications | Retained history and cleanup |
| React | `/scopes` | Catalogue | Assignment, blocked deletion and resumable work |
| React | `/audiences` | Catalogue | Assignment, dependency and deletion |
| React | `/users` | Users | Profile, lockout, recovery, disablement and deletion |
| React | `/roles` | Roles | Creation, permission assignment and last administrator |
| React | `/grants` | Access | Session, authorization and token revocation |
| React | `/audit` | Audit | Journal selection, search and restricted evidence |
| React | `/configuration-health` | ConfigurationHealth | Stale, interrupted, resolved and confirmed recheck |
| React | `/key-inventory` | KeyInventory | Missing, expiring, retained and revoked visibility |
