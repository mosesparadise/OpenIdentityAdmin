# Access verification and limits

## Acceptance evidence

| Item | Scenario and expected evidence |
| --- | --- |
| AC01 · FR-08 | `ApplicationScopeBrowserTests` withdraws remembered consent by keyboard, checks both dependent UserInfo challenges and retains independent access. `WithdrawalEvidence.ForeignAsync` uses genuine issuer proof with another subject's native authorization. `ManagedOfflineTests` retains the separate family action. |
| AC02 · FR-10 | `ProtectedDocumentHttpTests` changes live permissions on both stores and checks both versioned transports. `ProtectedViewerBrowserTests` verifies paths in the real Swagger UI and Scalar documents. |
| AC03 · FR-10, NFR-08 | `WithdrawalEvidence.ReadAsync` follows a one-row cursor across real token metadata and asserts the field allowlist. The order uses creation time and a private database key. The cursor contains UTC ticks and an offset for ties. Concurrent changes can shift a page. |
| AC04 · FR-10 | `ProtectedDocumentHttpTests` checks independent access, body bounds and session-handle omission. `ApplicationScopeBrowserTests` visits all three collections. Local records have no application binding. Idle and absolute deadlines describe stored state only. |
| AC05 · FR-10, NFR-05 | `ManagedRememberedTests.Given_ExactRememberedScopes_When_ConsentPromptOrLargerRequestArrives_Then_ExplicitReviewIsRequired` also exercises an unconfirmed command, missing proof, failed audit, repeat receipt, one committed audit and revoked child tokens. `ConsentCommitObservation` measures from the matching commit to completed UserInfo denial on both already-warm issuers. The separate parent-only invalidation oracle remains in place. |

## Review decisions

Architecture, security and test review identified the parent/child distinction, account binding, independent session permission, audit failure and post-commit timing. Use only the managed policy boundary, current account and named permissions. Keep spent offline evidence and revoke through native managers. The API review led to exact session statuses, padded filter rejection, consistent subject lengths and finite reason and confirmation schemas. UX review led to persistent applied filters, heading focus, distinct grant IDs and sized checkbox targets. A browser reflow assertion caught the initial undersized control.

## Local verification

Using .NET 10.0.405 and Node 24.19.0, the solution build and `python3 scripts/check-static-analysis.py --self-test` passed. Ran the four real generation tests, `python3 scripts/export_api_contracts.py`, contract generation, compatibility against the trusted main commit, 48 contract tests, UI build, regeneration and type checks and 190 frontend tests. The Aspire fixtures originally omitted the new routes. Registering them in both test hosts corrected the 404 responses. The repeated live permissions and remembered-grant withdrawal scenarios passed on PostgreSQL and SQL Server, including the five-second observation on each.

Full hosted verification, including Chromium, WebKit, mutation and coverage, remains a merge gate. Use the PR checks for the reviewed revision. These checks do not establish production throughput, external validator behavior or logout at relying parties. See [operating instructions](../../docs/operations/administrator-accounts.md#review-and-withdraw-managed-access). Durable subject-wide jobs remain next.

## Follow-up checks

The cross-account and existing offline withdrawal cases passed with both databases. After correcting the isolated browser profile's development certificate access, rerun the two provider journeys with the enlarged native checkbox. Keep both browser engines in hosted verification.

[Hosted contract verification](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49939914046) reported GHSA-p4f5-76q4-ffq7 for the pinned Scalar reproduction tool. [The bounded assessment](../../eng/contracts/vendor/activation-review-2026-12-17.json) records the exact npm result and the development server's absence from the served profile. Independent review agreed with the scope. The existing comparison and artifact pins are unchanged. All nine supply-chain controls and the live npm and NuGet checks passed locally.
