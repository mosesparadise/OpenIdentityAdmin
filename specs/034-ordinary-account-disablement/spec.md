# Disable an ordinary account

An administrator with current `users.disable` can review a known ordinary account, select security or offboarding as the reason and confirm disablement with recent MFA. FR-05 and FR-11 require a versioned, audited change. Self, bootstrap identities and privileged targets remain under administrator governance. A disabled account remains in the directory.

After commit, the issuer rejects new sign-ins and token exchanges. Previously established local sessions and live native grants are revoked. Third-party offline access-token validators can accept a previously issued token until expiry plus their accepted clock skew.
