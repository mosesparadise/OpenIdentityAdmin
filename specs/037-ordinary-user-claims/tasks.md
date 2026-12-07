# Ordinary user claim assignment tasks

- [x] T001 Trace FR-05, existing ordinary-account permissions and current issuer disclosure to the [specification](spec.md). Architecture and test review confirmed that the native store exists, that existing user claims carry no administrative grant, and that the project has no product catalogue of editable account claims.
- [ ] T002 Record the catalogue decision. The proposed design lets deployments configure allowed attributes and values. A fixed product catalogue needs an initial named attribute and its values.
- [ ] T003 Implement bounded catalogue validation, ordinary-target review, a versioned native assignment and atomic audit. Exercise rejection, duplicate submissions, concurrent changes and audit rollback on both providers.
- [ ] T004 Deliver the management API, browser BFF, generated contract and Users form. Verify current grants, MFA, antiforgery, keyboard interaction and both protected documentation viewers.
- [ ] T005 Verify token and UserInfo disclosure, administrator authority, provider and browser coverage, and record hosted acceptance.
