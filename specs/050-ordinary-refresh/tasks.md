# M06-B tasks

## Current behavior and policy review

- [x] OR01 · Pin discovery and registration eligibility in ManagedCacheHttpTests.
- [x] OR02 · Check offline requests after remembered sign-in in ManagedRememberedTests.
- [x] OR03 · Check both signed lifetimes against the original upper bound in ManagedTokenOracle.
- [x] OR04 · Preserve a fresh code through a wrong-grant request in ManagedTokenHttpTests.
- [x] OR05 · Check paired rejected renewals, original UserInfo access and separate real code replay in ManagedTokenHttpTests and ManagedTokenReplayTests.

## Approved implementation · 16 December 2026

- [x] Record the owner's [A-012 decision](../../docs/approval.md).
- [x] OR06a · Reserve offline policy administration in the versioned PlatformAdministrator bundle. Verify fresh bootstrap, historic receipts, specialist isolation and downgrade protection.
- [x] OR06b · Initialize independent disabled policies on upgrade, create and clone on both databases. Verify rollback, drift and replay.
- [x] OR07 · Implement the privileged, MFA-bound review and withdrawal operation, management contracts, BFF and accessible UI.
- [x] OR08 · Require separate account consent and personal withdrawal for the same eligible subjects.
- [x] OR09 · Link the offline session, current disclosure policy, narrowing and absolute expiry to the grant.
- [x] OR10 · Enforce single-use rotation and failure-safe issuance.
- [x] OR11 · Revoke the family on replay. Prove races, recovery and two-host enforcement before enabling refresh.

[Verification and limitations](verification.md#or0711--internal-managed-renewal) · [Operator recovery](../../docs/operations/administrator-accounts.md#managed-offline-access) · Production remains outside A-012.
