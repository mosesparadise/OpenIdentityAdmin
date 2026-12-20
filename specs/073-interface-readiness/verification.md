# Item reviews and verification

- T001 · Reviewed all 12 mapped document routes against the BFF allowlist. Spec Kit prerequisites, exact route comparison and negative tests for missing, added and duplicate routes passed.

- T002 · Matched all 39 issuer page routes to source files and documented baseline text handling. Both drift tests passed including malformed directives, renamed pages and exclusion of partials.

- T003 · Reproduced overview cards on Access before fixing route selection. The rendered regression, active link and retired page checks, type checks and seven deterministic assets passed. Reviewed authenticated-only link visibility.

- T004 · Reproduced the signed-in prompt error before fixing it. Rendered tests now cover signed-in and anonymous content, passkey guidance and protected documentation links. Type checking and deterministic asset checks passed.

- T005 · Reviewed resource bindings and preserved appearance storage identifiers. Rendered skip, home, navigation and theme controls, type checking and generated asset parity passed.

- T006 · Reviewed all five states, passkey guidance and removal of stale account details. Render checks, 11 session tests, type checking and deterministic assets passed.

- T007 · Reviewed heading focus only on user rechecks, with no focus change on background expiry. Render tests passed for the stable target, retry, disabled state and live details. Browser focus verification follows in T010.

- T008 · Inspected compiler-based JSX checks against literal, conditional, interpolated and accessible names. Five failing fixtures and a route-attribute control passed inside npm run check alongside resource, type and asset checks.

- T009 · Reproduced Escape losing focus with shipped assets in Chromium. Confirmed Enter, Tab, Escape, closed tab order and focus across 320, 641 and 640 pixel widths after the fix. Types, rendered checks and asset verification passed.

- T010 · All eight WorkspaceBrowserTests passed on Chromium with PostgreSQL and SQL Server, including axe, responsive themes, offline retry, focus, expiry and no-script navigation. Full UI verification passed with 104 locked dependencies. Inspected only synthetic and anonymous evidence.

- T011 · Reviewed common registration and preserving the pilot-only scheme. Both real TestServer profiles passed rendered layout, theme and independent resource resolution tests.

- T012 · Reproduced a revealed password remaining visible on pagehide. Chromium then verified remasking with independent labels. Both Host tests passed. Reviewed native field semantics and updated the contrast fixture and pilot keyboard control.

- T013 · Chromium verified localized busy and restored labels without exposing the decorative arrow in the accessible name. Both Host tests passed. Reviewed the contrast fixture and keyboard assertions.

- T014 · Three compiled Host cases passed including a rendered direct challenge with an independent synthetic locator. Verified unchanged field names, autocomplete, paste guidance and help associations.

- T015 · Reviewed unchanged intent, interaction, antiforgery and restart handling. Four Host cases passed including independently pinned generic denial and application guidance. Real presentation coverage follows in T019.

- T016 · Four Host cases passed including real recovery links, password guidance and the challenge heading. Reviewed passkey links, generic errors, antiforgery and hidden state.

- T017 · Five Host cases passed including the initial password form, absence of secret fields and one-time warnings. Reviewed encoded dynamic values and unchanged secret markers.

- T018 · All seven Host cases passed, including both 400 responses without a form or continuation. Reviewed credential clearing, generic denial and local redirects. Retired seven page-model allowances. The quality inventory identified two remaining contrast fixture findings for T019.

- T019 · Reviewed 56 neutral bindings and seeded parity failures. Fixed a shifted submit arrow after eight pixel failures. Rechecked with a private DejaVu Sans fontconfig matching the baseline, unchanged tolerances and localized accessible names. All 14 issuer and eight administrator sign-in Chromium cases passed across both stores, plus seven Host cases, UI verification and code quality. Retired both contrast markup allowances.
