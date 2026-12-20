# Item reviews and verification

## Acceptance evidence for this increment

| Requirement | Work | Repeatable evidence | Open review |
| --- | --- | --- | --- |
| FR-19 | T001–T008, T011–T019 | `InventoryTests`, `verify_admin_ui.py`, `AccountTextTests` and the [state register](../../docs/engineering/interface-inventory.md) cover route drift, shell and session copy, seven issuer pages, two shared controls and the layout. | Management features, other issuer pages and complete state coverage |
| NFR-09 | T007–T010, T012–T019 | `WorkspaceBrowserTests`, `SessionLoginPresentationBrowserTests` and `LoginBrowserTests` cover keyboard navigation, retries, masking, accessible names, automated accessibility and reflow. | [Manual procedure](quickstart.md), screen reader checks, real zoom, password managers and trained administrator timing |
| NFR-12 | T009–T010, T013, T019–T020 | Chromium on PostgreSQL and SQL Server passed 8 workspace, 8 administrator presentation and 14 issuer cases including `ContrastExperimentTests`. Existing Chromium login and error baselines were preserved. | Remaining snapshots and the full nightly and release browser matrix |

[Review findings](research.md) led to shared account localization, corrected route-specific guidance, retry and menu focus handling and the provider-backed browser regressions above. The automated results are local evidence. Hosted checks attach to the exact PR revision. No deployment or accessibility certification is implied.

## Per-item record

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

- T020 · Full analysis found CA1716 on the public anchor in Shared. Moved the type and neutral file together into Accounts. Locked restore and full build passed with no warnings, as did static controls, formatting, code quality, five architecture and 49 focused Host tests, 2,701 Host inventory, UI verification, three inventory tests, 17 local links and the rerun of all 30 Chromium cases. Reviewed remaining manual gates and kept M09-A partial.

## T010 follow-up after hosted verification

The [SQL Server WebKit session job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50629976958/job/156228833532) observed the menu still expanded during an immediate attribute read after Enter. The failure alone cannot distinguish delayed rendering from lost input. Playwright now checks each rendered state before sending the next key. The test retains one keypress per action and checks focus, link visibility, Tab order, Escape and accessibility. No timeout, skip or application change was needed.

The anonymous fixture passed 75 keyboard cycles in WebKit. The first local integration run against a stale dependency from the earlier PR failed Escape on both providers. After rebuilding all dependencies and verifying the exact UI bytes embedded in the test host, the two WebKit and two Chromium cases passed on PostgreSQL and SQL Server. The administrator test project build and code-quality checks passed.

The [second WebKit run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50638489796/job/156253192636) also failed to observe collapse after the accessibility scan. The keyboard test now uses the focused button for each Enter and verifies both focus and disclosure state without interrupting the sequence. An independent pointer cycle retains the scan of the expanded navigation, then closes it. Focus starts outside the sidebar before the next viewport to avoid triggering the deliberate focus-preserving expansion seen during repeated viewport testing.

The local anonymous WebKit fixture passed 75 cycles with viewport changes and accessibility scans. The final integrated cases passed on Chromium and WebKit for both stores. The exact cause of the earlier hosted failures remains unconfirmed. The revised test retains every state transition and uses no key retries or timeout changes.

## T019 follow-up for registration focus

The revised [WebKit session job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50646460290/job/156278186094) passed. In the [PostgreSQL registration job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50646460290/job/156278182570), the alert was visible with an empty focused element ID. Holding the shipped deferred script on a synthetic Chromium page reproduced the empty ID, then releasing it produced the expected focus by DOMContentLoaded. After observing the alert the test now waits for that document event before checking the original exact ID. The protected registration journey and accessibility checks are unchanged. Both database providers passed locally in Chromium and WebKit. The administrator test build and code-quality checks passed.

## T009 follow-up for delayed mobile layout changes

The [PostgreSQL WebKit job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50651438098/job/156293952735) observed the expanded attribute but failed to observe the session link. Holding a viewport notification until after Enter in a local WebKit fixture reproduced an explicit open being overwritten by a late mobile layout change. The hosted logs do not include event order. The resize handler now ignores obsolete match events and keeps an explicitly opened mobile menu open. A desktop transition still collapses the menu and transfers focus from the hidden trigger.

Regression tests cover the four resize outcomes. The delayed notification case failed before the change and passed after it. The rebuilt assets passed full UI verification, 75 WebKit cycles, Chromium breakpoint checks and the integrated anonymous workspace cases on both engines and both stores. On the same earlier hosted attempt, an unrelated storage cancellation test exceeded its existing deadline. Both storage cases and all 2,701 Host cases passed locally without changing limits.
