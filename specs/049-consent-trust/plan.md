# Delivery plan

First pin the current trust boundary. Use the existing native descriptor tests and real HTTPS registration fixtures. Change only the consent type in disposable storage to simulate configuration drift, check for a local denial and compare persisted state. Restore the explicit type and exercise the normal request. Verify one-time decisions independently of remembered approval. Keep the existing test identities, production behavior and workflow selection.

The second stage depends on [A-011](../../docs/amendments/A-011-managed-consent-trust.md). It would require a privileged operation, consent policy persistence, transactional audit, management API and BFF contracts, generated client and accessible review UI. The issuer must revalidate the exact decision during issuance, exchange and UserInfo. No configuration or role change is part of the first stage.

[Requirements review](checklists/requirements.md)
