# M06-B tasks

## Current behavior and policy review

- [x] OR01 · Pin discovery and registration eligibility in ManagedCacheHttpTests.
- [x] OR02 · Check offline requests after remembered sign-in in ManagedRememberedTests.
- [x] OR03 · Check both signed lifetimes against the original upper bound in ManagedTokenOracle.
- [x] OR04 · Preserve a fresh code through a wrong-grant request in ManagedTokenHttpTests.
- [x] OR05 · Check paired rejected renewals, original UserInfo access and separate real code replay in ManagedTokenHttpTests and ManagedTokenReplayTests.

## Activation depends on the owner decision

- [ ] Record the decision on [A-012](../../docs/amendments/A-012-ordinary-refresh.md) and any revisions.
- [ ] Implement the approved administration, consent, storage, issuer and revocation paths with real provider, browser, contract and fault verification. Keep refresh disabled until the whole path is ready.
