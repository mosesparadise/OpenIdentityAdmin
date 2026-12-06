# Account unlock verification

Architecture review identified that native Identity resets its failure count when it sets the five-failure lock. The writer rechecks the same tracked row on which the native store enforces concurrency, accepts an active lock with a zero count, and preserves the security stamp. Test review distinguished this case from a nonzero failure count below the threshold.

| Requirement | Evidence |
| --- | --- |
| FR-05, NFR-11 | AccountUnlockHttpTests creates a real native lock from failed password submissions, checks a correct password is denied, injects audit failure, races the API and BFF on one ETag, then signs in from a fresh browser and exchanges a real code. |
| FR-05, FR-11 | AccountEditorAuthorityTests covers protected targets on both transports and the original MFA expiry. UserProfileContractAssertions checks the unlock-only contract, closed schemas, precondition and browser proof. |
| NFR-12 | The Accounts browser scenario reviews a locked target, cancels, restores focus, submits one reviewed version and reopens the unlocked state. The deployed LocalDemo exercises the no-action view on the newly created account. Browser client controls reject ambiguous results and stale receipts. |

Local verification passed all 94 core, five architecture, 65 non-browser contract and 47 contract-tooling cases, five compatibility comparisons against main, and all 93 selection controls. The generated UI and browser contract type-check. UnlockBoundaryEvidence verifies a nonzero failure count, active lock on a disabled account, expired review and persisted post-unlock fields.

Both providers passed the disabled-account, natural-expiry and nonzero-counter checks. The first hosted lockout journey stopped before submitting its first password because the test relying party had no issuer address. The denied-password helper now sets its issuer from the running fixture when it starts a new browser. Local provider execution stopped during Aspire bootstrap. The hosted SQL Server Chromium sample also received HTTP 400 at its independent browser’s authorization callback. [PostgreSQL Accounts](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47679928043/job/146178631899) · [SQL Server Accounts](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47679928043/job/146178631901) · [Sample browser](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47679928043/job/146178631955)

Chromium exercised the locked-account workflow on both providers and WebKit passed on PostgreSQL. On SQL Server, WebKit timed out during the existing post-reload username search, before reaching unlock. The journey now waits until the directory shows its ready-state action, checks the search field value and submits the form with Enter. It still requires HTTP 200 for the exact username query and verifies the persisted profile version. [SQL Server WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47679928043/job/146178724821)

## Hosted acceptance

[PR #185](https://github.com/mosesparadise/OpenIdentityAdmin/pull/185) merged at `52cef078` with the same tree as the reviewed source `2fe5ccf5`. All 149 jobs passed together, including per-module coverage. [Verification acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47683531000/job/146204013602) · [Coverage](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47683531000/job/146201074020)

| Check | PostgreSQL | SQL Server |
| --- | --- | --- |
| Native Accounts, 58 authentication and 19 administration cases per provider | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47683531000/job/146190038300) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47683531000/job/146190038392) |
| Concurrent password interactions | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47683531000/job/146190038278) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47683531000/job/146190038272) |
| Authorization-code and token replay | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47683531000/job/146190038423) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47683531000/job/146190038410) |
| Protected API and BFF documentation | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47683531000/job/146190038377) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47683531000/job/146190038399) |
| Accounts in Chromium | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47683531000/job/146190086762) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47683531000/job/146190086790) |
| Accounts in WebKit | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47683531000/job/146190086831) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47683531000/job/146190086918) |
| Deployed Aspire LocalDemo | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47683531000/job/146190038336) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47683531000/job/146190038198) |
