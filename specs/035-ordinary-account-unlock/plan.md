# Implementation plan

Use the versioned Admin API and browser BFF for `GET` and conditional `POST /users/{id}/unlock`. Return only the ID, username, enablement, active lock status and review expiry. Bind the strong ETag to the action, target and native lockout observation. Bound the preview by the original authority and, when locked, the lock's expiry.

Admit a closed affirmative confirmation with current `users.unlock`, persisted MFA less than five minutes old and the original strong tag. Use the native Identity store on the transaction's context. Compare the tag from the tracked row, perform one concurrency-checked update, verify the saved state and commit one `UserUnlocked` audit. Recheck actor authority before commit. Reuse the existing account-purpose cookie proof and both permission-filtered documentation viewers.

In Users, support both directory selection and direct review by known ID. Show account identity, lock state and explicit keyboard confirmation. Recheck the review deadline before sending and require a distinct valid success receipt. An ambiguous result requires review before another submission.
