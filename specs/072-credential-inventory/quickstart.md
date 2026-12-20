# Verify an isolated inventory

Use the existing synthetic HTTPS fixture and [operator instructions](../../docs/operations/issuer-protection.md#inspect-issuer-keys-and-expiry). The fixture creates a private report directory and mounts only its path in the API configuration. Do not use a production issuer.

1. Build the locked solution with the pinned SDK and run the Host project with the KeyInventory filter.
2. In Administrator tests run Given_GenuineHttpsSession_When_ApplicationCreatedThenRead and Given_AuthenticatedAdministrator_When_RegisteringPublicDevice with both provider traits. Use the trusted loopback certificate and the required browser matrix.
3. Check that the Auditor sees three configured purposes, filters and fingerprints. Withdraw keys.read. Refresh must remove the rows. Missing data must produce an unavailable response for an authorized reader.
4. Regenerate native documents into artifacts/contracts. Check Admin.Contracts, both rendered references and the deterministic UI with scripts/verify_admin_ui.py. Record the commit and browser scope separately from operator rollout.
