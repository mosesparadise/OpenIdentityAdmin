# T019 · WCAG 2.2 AA review worksheet

**Qualified assessment pending.** All 55 Level A and AA criteria below await a reviewer’s decision. The prompts focus on this product. Use the [normative WCAG 2.2 criteria and conformance requirements](https://www.w3.org/TR/WCAG22/) for thresholds, definitions and exceptions. WCAG 2.2 removed 4.1.1 Parsing.

## Scope and method

1. Record build and configuration, provider, test date, qualified reviewer and role, OS, browser and version, input method, assistive technology and version, theme, viewport and actual zoom. Use a disposable deployment and synthetic accounts. Record findings without credentials, record values, page dumps or recordings of private steps.
2. Map the [interface inventory](../../docs/engineering/interface-inventory.md) to complete processes. Include issuer redirects, standalone BFF and issuer error pages, native prompts, password and MFA recovery, consent, session end and returns. Cover all steps of [registration](../074-application-readiness/research.md) and the administrator workflows in the [keyboard review](keyboard.md). Include third-party components and document any boundaries, dependencies and untested surfaces.
3. Test light and dark, compact and wide layouts, ordinary and long content, loading, empty, failure, denial, conflict, interrupted work and success. Include Chromium, Firefox and WebKit for critical journeys. Use real supported assistive technology, password managers and devices. Consult [visual review](visual-review.md) and [verification](verification.md) for reproducible controls.
4. Copy the result row for **each criterion and applicable state**. Give observed behavior and evidence for pass or fail. Explain any not-applicable decision or exception with the normative condition and the tested scope. Leave blocked or untested cases pending. A pass in one state cannot override a failure elsewhere.

| Criterion | Journey, step and state | Expected and observed | Result | Evidence or rationale | Defect, owner and retest |
| --- | --- | --- | --- | --- | --- |
| | | | Pending | | |

## Perceivable

| Criterion | Level | Reviewer prompt |
| --- | --- | --- |
| 1.1.1 Non-text Content | A | Check meaningful alternatives for icon actions and enrollment instructions. Exclude decorative marks from speech. |
| 1.2.1 Audio-only and Video-only (Prerecorded) | A | Inventory help and embedded media. Verify equivalent alternatives for single-medium material. |
| 1.2.2 Captions (Prerecorded) | A | Check synchronized help for accurate captions, including meaningful sounds. |
| 1.2.3 Audio Description or Media Alternative (Prerecorded) | A | Confirm equivalent access to visual instructions in synchronized media. |
| 1.2.4 Captions (Live) | AA | Inventory live synchronized media and verify captions where present. |
| 1.2.5 Audio Description (Prerecorded) | AA | Check that visual steps in synchronized video are described in audio. |
| 1.3.1 Info and Relationships | A | Examine labels, summaries, required fields, groups, table headers, job status and instructions in the accessibility tree. |
| 1.3.2 Meaningful Sequence | A | Compare reading order with visual order across breakpoints and conditional steps. |
| 1.3.3 Sensory Characteristics | A | Find instructions relying solely on position, shape, size, orientation or sound. |
| 1.3.4 Orientation | AA | Rotate mobile sign-in, recovery and confirmation flows. Keep progress and operations available. |
| 1.3.5 Identify Input Purpose | AA | Inspect recognized autocomplete purposes on personal fields, especially current and new passwords. |
| 1.4.1 Use of Color | A | Identify errors, selected rows, status and links without color. |
| 1.4.2 Audio Control | A | Inventory automatically playing audio over three seconds and test independent control. |
| 1.4.3 Contrast (Minimum) | AA | Measure rendered text including hints and error states in both themes. Check 4.5 to 1 for normal and 3 to 1 for large text. |
| 1.4.4 Resize Text | AA | Use browser controls up to 200%. Read long resource identifiers and operate all controls without loss. |
| 1.4.5 Images of Text | AA | Check whether instructions, examples and labels use real text where feasible. |
| 1.4.10 Reflow | AA | At 400% from 1280 CSS pixels verify vertical reading at 320. Check horizontal reading at 256 CSS pixels high where applicable. Justify any essential two-dimensional regions individually. |
| 1.4.11 Non-text Contrast | AA | Measure essential component boundaries, state, focus indicators and graphics against adjacent colors at 3 to 1. |
| 1.4.12 Text Spacing | AA | Apply all four overrides below together and check for overlap, clipping and lost actions including open menus and errors. |
| 1.4.13 Content on Hover or Focus | AA | Check additional content is dismissible, hoverable and persistent when applicable. |

## Operable

| Criterion | Level | Reviewer prompt |
| --- | --- | --- |
| 2.1.1 Keyboard | A | Complete all journeys without a pointer, including paging, dialogs, authentication and one-time disclosure. |
| 2.1.2 No Keyboard Trap | A | Exit navigation, selects, embedded viewers and prompts in both directions. |
| 2.1.4 Character Key Shortcuts | A | Inventory single-character shortcuts and check disable, remap or focus limits with dictation. |
| 2.2.1 Timing Adjustable | A | Evaluate each deadline, warning and extension path. Document any essential timing exception individually, including security rationale. |
| 2.2.2 Pause, Stop, Hide | A | Inspect automatic job refresh, movement and updating messages for user control or a justified exception. |
| 2.3.1 Three Flashes or Below Threshold | A | Check loading, refresh and theme transitions for hazardous flashing. |
| 2.4.1 Bypass Blocks | A | Use the skip link and landmarks on each shell and issuer page. Confirm the following Tab reaches content. |
| 2.4.2 Page Titled | A | Distinguish workspace, recovery and failure pages by their document titles. |
| 2.4.3 Focus Order | A | Follow search results, validation links, cancellation, sign-in return and retry after control removal. |
| 2.4.4 Link Purpose (In Context) | A | Check repeated row links in surrounding programmatic context. |
| 2.4.5 Multiple Ways | AA | Find pages by alternative navigation paths and identify process-step exceptions. |
| 2.4.6 Headings and Labels | AA | Distinguish scope from audience, disablement from retirement, and queued from completed work. |
| 2.4.7 Focus Visible | AA | Track the keyboard indicator in both themes, including after programmatic focus. |
| 2.4.11 Focus Not Obscured (Minimum) | AA | Confirm author content never fully hides a focused component at narrow sizes or zoom. |
| 2.5.1 Pointer Gestures | A | Test simple alternatives to any multipoint or path-based gestures. |
| 2.5.2 Pointer Cancellation | A | Press down, move away and release on consequential controls. Check abort or undo behavior. |
| 2.5.3 Label in Name | A | Compare visible wording to accessible names and try the visible words with voice control. |
| 2.5.4 Motion Actuation | A | Inventory device or user motion triggers and check an interface alternative and off switch. |
| 2.5.7 Dragging Movements | AA | Confirm any drag operation also works with a single pointer without dragging. |
| 2.5.8 Target Size (Minimum) | AA | Measure both dimensions at 24 CSS pixels. Check spacing or other applicable exceptions for smaller targets. |

## Understandable and robust

| Criterion | Level | Reviewer prompt |
| --- | --- | --- |
| 3.1.1 Language of Page | A | Verify the document language, including standalone errors. |
| 3.1.2 Language of Parts | AA | Check language changes in embedded guidance, considering proper names and technical terms. |
| 3.2.1 On Focus | A | Tab over appearance, navigation and sensitive actions. Check for unexpected context changes. |
| 3.2.2 On Input | A | Change profile, filter and audience. Check advance notice for context changes and avoid accidental writes. |
| 3.2.3 Consistent Navigation | AA | Compare repeated navigation across authorized routes and layouts. |
| 3.2.4 Consistent Identification | AA | Compare names and symbols for repeated actions across forms. |
| 3.2.6 Consistent Help | A | Check placement order of repeated contact, help and support mechanisms. |
| 3.3.1 Error Identification | A | Associate errors with fields and identify rejected credentials as a group without disclosing account status. |
| 3.3.2 Labels or Instructions | A | Find persistent label, format, required state and consequences before entry or confirmation. |
| 3.3.3 Error Suggestion | AA | Correct invalid redirects, dates and codes using safe suggestions. Check security-sensitive exceptions. |
| 3.3.4 Error Prevention (Legal, Financial, Data) | AA | Verify reversal, validation or review and confirmation for applicable stored-data changes, especially retirement and revocation. |
| 3.3.7 Redundant Entry | A | Follow multi-step setup and recovery. Verify reuse of earlier input and justify any necessary security re-entry. |
| 3.3.8 Accessible Authentication (Minimum) | AA | Test password manager fill, paste of passwords and codes, passkeys and fallback paths at every step. Check cognitive tests for supported mechanisms or alternatives. |
| 4.1.2 Name, Role, Value | A | Inspect accessible names, roles, state transitions, expanded menus and disabled controls with assistive technology. |
| 4.1.3 Status Messages | AA | Listen for progress, errors, filtered counts and results without moving focus. Check for duplicate speech or automatic disclosure of secrets. |

## Reproducing the spacing checks

[The workspace check](check-spacing.cjs) applies line height 1.5, letter spacing 0.12em, word spacing 0.16em and paragraph spacing after 2em. It verifies computed styles, page width and local boxes on the 12 anonymous routes at 320, 641 and 1280 CSS pixels in each appearance. A deliberately clipped heading must be detected while the document still fits. This samples layout geometry. Actual zoom, overlap, content loss in other states and comprehension require observation.

The issuer recovery heading with a wide fallback font and these overrides pushed the card 13 pixels past the right edge at 320 in a reduced reproduction in both engines. Allowing the heading to wrap kept the card inside its 16-pixel margins. BrowserLoginPresentation also checks the real issuer forms with temporary spacing overrides, restoring the original styles before interaction. The scope form exposes the complete selected resource below the native select even if a later search excludes it.

After the [browser setup](keyboard.md), run each installed engine from the repository root.

```bash
(
  cd src/frontend/IdentityPlatform.Admin.Ui
  node ../../../specs/076-interface-journeys/check-spacing.cjs "$IDENTITY_TEST_BROWSER"
)
dotnet test --project tests/aspire/IdentityPlatform.Administrator.Tests --no-build --parallel none \
  --filter 'FullyQualifiedName~SessionLoginPresentationBrowserTests|FullyQualifiedName~CatalogueBrowserTests'
```

## Decision

Keep FR-19 and NFR-09 open until the qualified review is recorded. Link each failure to a regression, rerun affected processes and record remaining gaps and reviewer disposition against the same build or a named successor. Automated checks alone cannot establish conformance.
