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
