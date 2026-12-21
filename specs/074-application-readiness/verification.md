# Item verification

See the [state inventory](research.md) for requirements and test boundaries. Hosted checks attach to the individual pull requests.

- T001 · Mapped eight registration profiles, independent list and session states, recovery and one-time disclosure to owners and test boundaries. Architecture, test and UX review confirmed shared form and focus constraints. Spec Kit prerequisites, three inventory tests, source checks for eight profile choices and six browser sources, plus the local links and task register passed.

- T002 · Matched all eight profile rows against isolated renders of the form, including callback, origin, sign-out, expiry, public key and disclosure controls. Reviewed field limits and credential handling against input and controller code. All 61 editor tests passed without skips.

- T003 · Reproduced the premature sign-in prompt during loading. The create action now describes each session state with linked help. Reviewed the unchanged session gate, separate list lifecycle and omission on the retired route. All five rendered session cases, the retired control and full UI verification including 104 locked dependencies passed.

- T004 · Pinned all eight option values and linked the selected profile guidance before the fields. The initial description assertion failed on the old markup. Reviewed PAR, RSA and single-view secret guidance against the selection matrix. All eight isolated renders, workspace checks and full UI verification passed.

- T005 · Reviewed the carry-forward rules and value-free announcement for all eight profiles. The UI verifier, profile matrix and Chromium switch, focus and reset checks passed.

- T006 · Reviewed labels, examples, summary links and descriptions across create, edit, replace and clone. Compared rendered HTML before and after for eight profiles with byte-identical results. The matrix, new mode assertions and UI verifier passed.

- T007 · Reviewed 15 shared messages at 26 sites. Substituting the text back reproduced the original validation module byte for byte. The UI verifier passed with the resource included in editor coverage and dependent test environments.

- T008 · Reviewed local validation reuse and the unchanged dispatch boundary. The UI verifier and Chromium passed for invalid edits, corrections, remaining keyboard links, resubmission and final removal. Shared URL error and description checks passed.

- T009 · Reviewed all 13 operations and the existing suspend handler. The UI verifier and Chromium keyboard check passed. The focused heading describes progress and the effect of stopping. Tab and Enter invoked Stop waiting once.

- T010 · Reviewed failure paths and checked the Chromium accessibility tree. The reason and recovery are in the heading description. The submitted clone ID stays outside it and Sign in remains keyboard accessible. The UI verifier passed.

- T011 · Reviewed confirmation after response validation, interruption, display expiry and replacement. All 61 editor tests and the UI verifier passed. Both public-key profiles retain creation status without secret guidance. A lost response remains uncertain.

- T012 · Reviewed the transient completion flag on all five profiles without secret disclosure and its absence on reads and dismissal. The UI verifier passed. Chromium exposed confirmation in the focused details heading description without registration values.

- T013 · Reviewed creation, replacement and cloning. Static instructions describe the heading, read-only field and hide button. The UI verifier and Chromium component check passed for keyboard dismissal, removal of the field and instructions, and focus restoration using a fixture value.

- T014 · Reviewed keyboard entry, linked correction, one submission, verified confirmation and explicit dismissal without logging field contents. Four real editor journeys passed across Chromium and WebKit with PostgreSQL and SQL Server. Code quality, analyzer build and formatting passed.

- T015 · Reviewed the rendered profile matrix and negative controls for hardcoded JSX and validation messages. All eight forms produced identical HTML before and after the extraction. Required fields, labels, help references, warnings and the UI verifier passed.

- T016 · Reproduced a clipped Chromium outline and an offscreen WebKit summary. Reviewed the submit-only scroll and field margins. The UI verifier, correction checks and [presentation matrix](presentation.md) passed with 288 focus measurements across 96 combinations.

- T017 · Reviewed synthetic lost replies alongside the real lifecycle and recovery jobs. All 32 creation combinations passed with bounded sends, correct outcomes and no retained fixture secret in recovery. All 62 editor tests and the UI verifier passed. See [interruption evidence](recovery.md).

- T018 · Reviewed the [timing exercise](timing.md), start and stop points, and redacted measurements. Quality, analyzer build, format and both providers passed on Chromium and WebKit. Scripted intervals ranged from 907 to 1663 ms. Human timing remains pending.

- T019 · Reviewed unsent, uncertain, conflicting, retired and confirmed registrations against UI labels and replacement behavior. Checked exact ID lookup, coordination and credential safeguards. The eight-profile render comparison, 62 editor tests and documentation controls passed.

- T020 · Verified the preceding 19 PRs against the ordered main history, tested trees and successful CI attempts. Reviewed the [remaining evidence](review.md) and updated the roadmap and interface register. Route, resource, link, profile, scope and UI checks passed. Human acceptance remains open.
