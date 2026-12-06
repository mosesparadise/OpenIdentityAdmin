# Unlock an ordinary account

FR-05 lets an administrator with current `users.unlock` review a known ordinary account and clear an active native password lock after recent MFA and explicit confirmation. A correct password must be accepted again after a successful unlock if the account is otherwise eligible. Administratively disabled accounts, the caller, administrator enrollment and bootstrap identities, reserved or permission-bearing role members, and machine subjects cannot be unlocked here.

An unlocked or naturally expired account has no action to confirm. A failed attempt below the lockout threshold remains counted. The change clears the lockout deadline and failure count and advances the native concurrency stamp. The security stamp, credentials, administrative enablement, grants and sessions retain their previous values. An unrevoked, unexpired pilot session may become usable again just as it can after natural lockout expiry.
