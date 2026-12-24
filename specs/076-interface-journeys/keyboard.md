# T018 · Keyboard navigation and screen reader review

**Human observations pending.** FR-19 and NFR-09 require keyboard and screen reader review. An accessibility tree describes the browser's output. Only a reviewer using assistive technology can judge the actual announcement, timing and ease of recovery.

## What the automated checks cover

On 24 December 2026 the generated workspace passed the [keyboard retry check](check-announcements.cjs) on Chromium 153.0.8010.12 and WebKit 26.6. It drives the same sequence on users, roles, scopes, audiences, audit, grants, configuration health and issuer keys. An intercepted session read returns 503. Tab reaches Skip to content, Enter moves to main, Tab reaches retry and Enter starts a second read. While the read is pending the route heading has visible focus and sign-in is absent. The anonymous result leaves focus on that heading and the next Tab reaches sign-in. Both engines keep the status element connected. Chromium also reports one exposed polite, atomic status in its native accessibility tree before and after retry. The check stores no tree dump.

Previously retry removed the focused control on the access screen and left focus on the document. The catalogue could offer sign-in before the session had been determined. The eight routes now share a persistent status while checking and keep controls and account data outside the announcement. The overview, session details and application screens use their own state handling.

After building the solution and installing the matching Playwright browsers, run from the repository root for each available engine. Select chromium, webkit or firefox. Use the repository's Aspire test prerequisites for the second command.

```bash
export PLAYWRIGHT_PACKAGE="$PWD/tests/aspire/IdentityPlatform.Administrator.Tests/bin/Debug/net10.0/.playwright/package"
export IDENTITY_TEST_BROWSER=chromium
(
  cd src/frontend/IdentityPlatform.Admin.Ui
  node ../../../specs/076-interface-journeys/check-announcements.cjs "$IDENTITY_TEST_BROWSER"
)
dotnet test --project tests/aspire/IdentityPlatform.Administrator.Tests --no-build --parallel none \
  --filter 'FullyQualifiedName~WorkspaceBrowserTests.Given_AnonymousWorkspace|FullyQualifiedName~WorkspaceBrowserTests.Given_ObservedWorkspace|FullyQualifiedName~OrdinarySessionBrowserTests|FullyQualifiedName~OrdinaryAuthenticatorBrowserTests'
```

The Aspire tests cover native skip navigation, recovery from a failed session read, password rejection and a rejected authenticator code. The issuer clears submitted values, focuses a generic error and associates that error with the relevant fields. The code field retains its instructions. See [verification](verification.md) for executed combinations. Firefox, OS-specific passkey dialogs and actual speech require separate observations.

## Review with a keyboard and an actual screen reader

Use a disposable deployment with synthetic records and the [surface inventory](../../docs/engineering/interface-inventory.md). First use the keyboard alone. Repeat using screen reader navigation and forms mode. Suggested combinations include NVDA with Firefox and Chrome on Windows and VoiceOver with Safari on macOS. Record the exact versions and keyboard settings. Exercise both appearances and a narrow viewport. Use the device's supported assistive technology for passkey prompts. Do not record speech, entered values, page contents, identifiers, codes or screenshots of authenticated states.

| Journey | What to operate and listen for |
| --- | --- |
| Shell and session | Read the title, landmarks and headings. Tab and reverse through navigation, open the compact menu, dismiss with Escape, change appearance and skip to main. Confirm a visible, unobscured focus indicator and a predictable return. |
| Unavailable or expired session | Reproduce a failed read using a test harness. Retry with Enter. Check the progress and final result are understandable without moving through the whole page. Verify old identity information disappears. Note any stale, duplicate or missing speech. |
| Administrator and ordinary sign-in | Try password manager entry and paste. Reject synthetic credentials, follow the summary and return to each empty field. Check generic feedback plus instructions, masking and the next step. Repeat with an invalid authenticator code, then recover successfully. |
| Consent, account security and recovery | Review scope choices, denial and approval, factor enrollment, replacement, lost factor recovery, passkey cancellation and logout. Check names, state changes, safe exits and the platform prompt's return target. Never transcribe secret output. |
| Applications and catalogue | Use [registration scenarios](../074-application-readiness/research.md), correct an error, review confirmation and reach disclosure deliberately. Search, page, inspect, edit, clone and cancel credential changes. Distinguish disablement, permanent retirement, job admission and completion. Verify lookup actions leave drafts intact. |
| Users, roles and grants | Review row context, change filters and return after cancelling an action. Check permission choices, subject and revocation scope, pending status, conflict recovery and access denied. |
| Audit, configuration and keys | Correct dates, inspect a result, review export feedback, evaluate health and distinguish key purpose and expiry. Include slow responses, empty results and failures. Verify state is discernible without color. |

For each attempt record build, journey and state, reviewer and date, OS, browser, assistive technology, theme, viewport, keys, expected and observed focus, a sanitized description of the meaning announced, outcome and issue or retest reference. Mark unobserved combinations pending. For failures add a minimal regression and repeat the affected journey with the original setup before closing the finding.
