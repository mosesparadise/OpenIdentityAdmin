# Custom role removal verification

| Requirement | Verification |
| --- | --- |
| FR-05, FR-06 | The removal theory in `MembershipRemovalHttpTests` uses native Identity roles, two ordinary users and an opaque role ID. It checks exact subtraction, the surviving legacy role name, the other user's membership and both stamp rotations. `MembershipHttpTests` also removes a role from a full 64-role set. |
| FR-06, NFR-11 | A fault during the second removal audit must leave both stamps, the membership and audit history intact. Racing one bearer and one cookie removal with the same ETag must produce one success and one stale precondition. A fresh repeat against the absent edge returns conflict. |
| FR-11, FR-16 | Contract assertions exercise grant-filtered API and BFF documents, recent MFA, the conditional request, cookie proof and the complete response. Both documentation viewers consume these documents. The browser submits the role ID in JSON and validates the entire remaining roster and response version before reporting success. |
| NFR-12 | The shared Accounts browser journey assigns a role, reopens the editor, cancels removal using the keyboard, checks focus restoration, confirms removal, navigates away and reopens the empty roster. The same journey runs in deployed LocalDemo. |
| FR-05, privileged administration | The native cases cover the protected pilot, reserved roles, grant withdrawal, stale MFA and a custom role carrying a permission claim. Missing and wrong-purpose browser proofs are exercised with a valid ETag and an eligible assigned role. |

Architecture review identified previously assignable opaque role IDs and keyboard focus after selecting a row. The fixed action path preserves the exact role ID in the existing bounded JSON body. Confirmation focuses Cancel, and cancelling restores the row’s Remove button. Test review added the missing-proof and wrong-purpose controls and reconciled the new operation and test identities.

Local checks passed for all 94 core, 5 architecture and 65 non-browser contract cases. All 47 contract-tooling cases and five compatibility comparisons against main passed. UI checks verified the generated bundle and test inventory. All 93 matrix-selection controls passed, and the full native administrator catalogue matched the checked-in test identities.

The supplemental local run of the two provider removal cases stopped during Aspire bootstrap before either case reached the membership endpoint. The local harness reported startup failure on both providers. Hosted native Accounts and LocalDemo jobs supply the provider execution evidence below.

The first feature workflow encountered HTTPS connection failures for signed Noble indexes on multiple disposable GitHub runners before their browsers launched. An isolated APT check reproduced that failure on the previous split primary/security configuration. Ubuntu’s regional HTTPS archive, its primary archive alone and its dated snapshot each supplied signed package indexes and a verified native package. The hosted setup now gives APT an ordered HTTPS mirror list, starting with the regional Ubuntu archive. Suite declarations, signing keys and the 420-second signed refresh continue to apply. The 11 preparation controls include permission checks and rollback. Independent hosted jobs installed the pinned Chromium and WebKit engines with their native packages. [First workflow](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47594392131) · [Signed package comparison](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47595200540) · [Pinned browser installs](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47595533160)

## Hosted acceptance

[PR #181](https://github.com/mosesparadise/OpenIdentityAdmin/pull/181) merged at `d5f5c20f` with the same tree as the reviewed source `8dc7af5f`. All 149 jobs passed together. [Verification acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47596028582/job/145925117724) · [Coverage](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47596028582/job/145923106428)

| Check | PostgreSQL | SQL Server |
| --- | --- | --- |
| Native account membership, concurrency and rollback | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47596028582/job/145913252611) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47596028582/job/145913252528) |
| Protected API and BFF documentation | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47596028582/job/145913252617) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47596028582/job/145913252562) |
| Accounts in Chromium | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47596028582/job/145913308006) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47596028582/job/145913308157) |
| Accounts in WebKit | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47596028582/job/145913308014) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47596028582/job/145913308162) |
| Deployed Aspire LocalDemo | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47596028582/job/145913252471) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47596028582/job/145913252600) |
