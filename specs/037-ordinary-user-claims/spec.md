# Assign a claim to an ordinary account

FR-05 calls for an administrator to assign claims to ordinary users. In **Users**, the administrator should be able to open a known account, review the claims managed by this editor, select an allowed type and value, and confirm the assignment. The next product decision is which claim types and values the editor may manage. [Approved FR-05 and FR-06](../../docs/approved-v0.2/00-prd.md) · [Account directory boundaries](../027-user-directory/spec.md)

## Proposed claim catalogue

Let each deployment configure a finite list of administrative attributes and the allowed values for each. For example, a deployment could offer a “Department” field with “Support” and “Operations” as choices. These are illustrative entries. A fresh installation would start with an empty catalogue. The management API would validate the selection against its current catalogue on every write. Store managed types under a dedicated namespace controlled by the product so a catalogue entry cannot map to a reserved or pre-existing Identity claim.

The alternative is to ship a fixed product catalogue. That requires identifying the first account attribute and its permitted values. The approved requirements and current implementation establish neither. The existing synthetic profile claim is a preservation test fixture. [Legacy account fixture](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/AccountEditorLegacy.cs)

Both designs keep this information in account administration. Administrative privileges come from the existing role and governance rules. The issuer’s approved email and verification claims come from the current Identity account under the existing consent rules. Extending tokens or UserInfo to disclose another attribute requires its own purpose, consent and destination decision. [Approval record](../../docs/approval.md) · [Claim disclosure policy](../023-scope-audience-catalogue/data-model.md) · [Governance grants](../../src/persistence/IdentityPlatform.Infrastructure/Features/Identity/Governance/GovernanceGrants.cs)

## Assignment and protection

- Follow the ordinary membership editor’s permission model. The proposed editor uses current `users.write`, with fresh MFA within five minutes for assignment. Searching the directory uses `users.read`. An administrator with just the write grant can open an account by its known ID. [Membership editor](../032-custom-role-assignment/spec.md)
- Recheck the actor, ordinary target, effective catalogue and reviewed version in the transaction. Protect self, machine subjects, bootstrap and enrolled administrators, and privileged memberships. Reject reserved names and aliases at the server. Show only the editor’s managed attributes. Preserve unrelated native user claims, including legacy values that may contain private data.
- Apply the selected assignment through ASP.NET Core Identity. Use a strong version tied to the account, managed assignments and effective choices. A stale review requires a new read. Repeated or simultaneous submissions of the same reviewed assignment can produce at most one native change and one audit event. Record the actor, target, action and outcome without copying the claim value into the audit, logs or error responses.
- Use the versioned management API and cookie-backed BFF, including a purpose-bound antiforgery proof for browser writes. Publish their permission-filtered contracts in Scalar and Swagger UI. [Management contracts](../../docs/approved-v0.2/04-data-api-contracts.md)

## Acceptance

| Scenario | Required evidence |
| --- | --- |
| Review and assign | On PostgreSQL and SQL Server, an authorized administrator assigns one allowed value and reads it back through a fresh request. Verify exact native storage, one audit, and preservation of unrelated claims. |
| Invalid or stale selection | Exercise unknown types and values, reserved aliases, protected targets, withdrawn authority, expired MFA, missing browser proof and stale versions through the actual API and BFF. Verify the persisted state after each rejection. |
| Concurrent submission and audit failure | Two writers submit the same reviewed version. Verify at most one change. Interrupt audit persistence and verify both the assignment and audit roll back. |
| Authority and disclosure | Verify that the account gains no administrative permission, and that its ID token, access token and UserInfo omit the assigned attribute. Exercise existing consented email as a positive control. |
| Administrator experience | Exercise the Users journey on both providers in Chromium and WebKit. Verify keyboard review, cancel, focus restoration, confirmation, and the response when another administrator changes the account first. Verify both protected documentation viewers. |
