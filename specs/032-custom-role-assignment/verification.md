# Ordinary role membership verification

| Requirement | Scenario and evidence |
| --- | --- |
| FR-05, FR-06 | MembershipHttpTests exercises both transports on PostgreSQL and SQL Server. The race starts from one ETag and two proposed roles. It checks one 200, one 412, the exact native edge, stamp rotation and the correlated user and role audit records. |
| FR-06, NFR-11 | Failure during the second audit save must roll back the first audit, both native stamps and the membership. A 63-role target can accept one addition. Further requests preserve the full 64-role set. |
| FR-05, privileged identity controls | Read-only grants, stale MFA, self, reserved roles and the manifest-bound pilot are checked independently. Permission claims on custom roles invalidate the association. Ordinary claims and legacy display names are preserved. |
| FR-11, FR-16 | Native contract assertions check the closed request, assigned role, complete response, permission, MFA and grant-based visibility. Generated browser checks verify the two required write headers. Both Scalar and Swagger UI consume these same documents. |
| NFR-12 | The shipped Users editor displays assigned roles, accepts an exact custom role ID and refreshes the complete set. UserProfileBrowserJourney checks the conditional POST and reopens the editor to find the persisted edge. LocalDemo runs the same steps on the deployed graph. |
| NFR-11 | Frontend cases exercise malformed, stale and foreign observations, late antiforgery proof, exact additive receipts and one POST per user action. The reviewed test inventory binds three provider scenarios per provider. |

Architecture and test review identified the pilot’s zero-membership requirement, existing custom-role claim validation, independent membership editor access, and the need to verify native stamp rotation and rollback. The implementation protects the manifest-bound subject, checks claim types in one bounded query for existing roles, and accepts a known user ID when directory access is denied. Stamp assertions use one-way fingerprints.

The first deployed PostgreSQL journey confirmed the membership POST and receipt, then timed out reopening the user after returning to the directory. The Back button forwarded a React click event to the parent’s optional status-message argument. The corrected button invokes the completion callback with no argument. The deployed regression closes and reopens the editor and requires the persisted role.

On reviewed source `b09700dd`, both native Accounts suites and all four Accounts browser jobs passed. The first attempt also reported a PostgreSQL Chromium timeout after consent in a second sample session and a SQL Server browser navigation failure while checking the session after a disposable restart. Both deployed cases passed on the full rerun of the same commit. [First Chromium result](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47544002130/job/145748618360) · [First restart result](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47544002130/job/145748618293) · [Chromium rerun](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47544002130/job/145759678456) · [Restart rerun](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47544002130/job/145759678585)

The coverage check on the second attempt rejected an input whose recorded `runAttempt` differed from the running job. The workflow held same-named report artifacts from both attempts. Acceptance requires a complete fresh workflow run with consistent artifact provenance. [Coverage result](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47544002130/job/145770339299)

## Hosted acceptance

[PR #179](https://github.com/mosesparadise/OpenIdentityAdmin/pull/179) merged at `563edfea` with the same tree as reviewed head `03a9b7f9`. All 149 jobs passed together in attempt 1. [Verification gate](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47551194768/job/145783720856) · [Per-module coverage](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47551194768/job/145782823318)

| Membership assignment verification | PostgreSQL | SQL Server |
| --- | --- | --- |
| Native account and membership transactions | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47551194768/job/145771107383) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47551194768/job/145771107251) |
| Permission-filtered API and browser documentation | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47551194768/job/145771107458) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47551194768/job/145771107443) |
| Shipped UI in Chromium | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47551194768/job/145771153629) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47551194768/job/145771153626) |
| Shipped UI in WebKit | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47551194768/job/145771153598) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47551194768/job/145771153690) |
| Deployed assignment, navigation and restart in LocalDemo | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47551194768/job/145771107260) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47551194768/job/145771107248) |
| Deployed Aspire sample in Chromium | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47551194768/job/145771107208) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47551194768/job/145771107240) |
| Deployed Aspire sample in WebKit | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47551194768/job/145771107267) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47551194768/job/145771107229) |
