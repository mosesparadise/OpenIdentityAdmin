# Account unlock verification

Architecture review identified that native Identity resets its failure count when it sets the five-failure lock. The writer rechecks the same tracked row on which the native store enforces concurrency, accepts an active lock with a zero count, and preserves the security stamp. Test review distinguished this case from a nonzero failure count below the threshold.

| Requirement | Evidence |
| --- | --- |
| FR-05, NFR-11 | AccountUnlockHttpTests creates a real native lock from failed password submissions, checks a correct password is denied, injects audit failure, races the API and BFF on one ETag, then signs in from a fresh browser and exchanges a real code. |
| FR-05, FR-11 | AccountEditorAuthorityTests covers protected targets on both transports and the original MFA expiry. UserProfileContractAssertions checks the unlock-only contract, closed schemas, precondition and browser proof. |
| NFR-12 | The Accounts browser scenario reviews a locked target, cancels, restores focus, submits one reviewed version and reopens the unlocked state. The deployed LocalDemo exercises the no-action view on the newly created account. Browser client controls reject ambiguous results and stale receipts. |

Hosted acceptance is pending.

Local verification passed all 94 core, five architecture, 65 non-browser contract and 47 contract-tooling cases, five compatibility comparisons against main, and all 93 selection controls. The generated UI and browser contract type-check. UnlockBoundaryEvidence verifies a nonzero failure count, active lock on a disabled account, expired review and persisted post-unlock fields.
