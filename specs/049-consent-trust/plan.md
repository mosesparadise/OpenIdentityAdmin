# Delivery plan

First pin the current trust boundary. Use the existing native descriptor tests and real HTTPS registration fixtures. Change only the consent type in disposable storage to simulate configuration drift, check for a local denial and compare persisted state. Restore the explicit type and exercise the normal request. Verify one-time decisions independently of remembered approval. Keep the existing test identities, production behavior and workflow selection.

The second stage depends on [A-011](../../docs/amendments/A-011-managed-consent-trust.md). It requires a privileged operation, consent policy persistence, transactional audit, management API and BFF contracts, generated client and accessible review UI. The issuer must revalidate the exact decision during issuance, exchange and UserInfo. No configuration or role change is part of the first stage.

[Requirements review](checklists/requirements.md)

## Authority upgrade · CT04a

Use the versioned bootstrap catalogue and the platform database migrations. On populated installations verify the full previous PlatformAdministrator bundle and room for one more claim under the governance limit. Serialize upgrade with role and governance changes, insert one permission, rotate the role stamp and advance the authority revision. Preserve version 1 and 2 receipts for replay. A version 3 receipt prevents rollback to an incompatible binary. A new permission by itself cannot waive a consent prompt.
