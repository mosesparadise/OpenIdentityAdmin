# Registration reflow and focus

The [layout control](check-layout.cjs) renders the actual CreateForm with local validation and the shipped stylesheet. Its submit callback only returns field errors. The fixture contains no accounts, requests, secrets or screenshots.

Run from the repository root with restored UI dependencies, built assets, a Debug build of the administrator tests and their Playwright browsers installed. Use each browser's installation directory if they are separate.

```bash
export PLAYWRIGHT_PACKAGE="$PWD/tests/aspire/IdentityPlatform.Administrator.Tests/bin/Debug/net10.0/.playwright/package"
cd src/frontend/IdentityPlatform.Admin.Ui
node ../../../specs/074-application-readiness/check-layout.cjs chromium
node ../../../specs/074-application-readiness/check-layout.cjs webkit
```

## Measurements

For each of eight profiles in light and dark themes at 320, 768 and 1280 CSS pixels wide by 900 high, tab from the profile selector, submit an empty form with Enter and activate the first error link with Tab and Enter. After two animation frames require the expected palette, no document overflow, actual keyboard focus, a solid outline of at least three pixels and the entire focused element including the offset and outline inside the viewport.

Before the fix Chromium placed the first linked field within one pixel of the top edge at 320 pixels, clipping its seven-pixel outline area. WebKit left a focused summary above the viewport after submission. A scroll margin now protects the field and the invalid submit handler scrolls the summary into view. Correcting a field does not trigger this scroll.

| Browser | Combinations | Focus measurements |
| --- | ---: | ---: |
| Chromium 153.0.8010.12 | 48 | 144 |
| WebKit 26.6 | 48 | 144 |

The [full browser journey](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/EditorRecoveryJourney.cs) covers the integrated shell, real writes and accessibility scans. The isolated measurements supplement those checks. Screen reader review, real zoom and visual sign-off remain open.
