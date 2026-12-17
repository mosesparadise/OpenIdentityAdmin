# Revocation verification

The existing provider journeys exercise the actual HTTPS issuer, OpenIddict 7.7.2, production stores, synthetic users and disposable keys. The cases extend the existing inventory. No matrix filter, threshold or exclusion changes.

| Requirement | Evidence |
| --- | --- |
| RV01 · FR-09 | ManagedConsentHttpTests and RevocationEvidence verify discovery, authentication methods, RS256, duplicate fields, an advisory hint, no cookies, no redirect, no-store and the same empty result after a repeat, random input or spent authorization code. |
| RV02 · FR-03 | KeyedMachineJourneyTests checks signed surrender, unknown tokens and assertion reuse across both endpoints. KeyedWebJourneyTests checks signed family withdrawal. BrowserClientJourneyTests checks the registered origin, a second valid client and an independent token. NativeClientJourneyTests and PublicDeviceJourneyTests exercise public identification and reject credential confusion. |
| RV03 · FR-09 | ManagedConsentHttpTests verifies live UserInfo and introspection before and after surrender. MachineClientJourneyTests verifies another live machine token survives. RevocationEvidence checks the exact client audit. |
| RV04 · A-012 | ManagedOfflineTests exercises access-only surrender followed by successful renewal, a spent refresh submission, simultaneous client revocations on two issuers, one family audit and unaffected renewal for another approval. A post-save fault must produce an unavailable response and leave the previous credential usable. |
| RV05 · NFR-02 and NFR-08 | [Integration procedure](../../docs/operations/managed-revocation.md). Use the hosted run on the final commit for both provider matrices, coverage, mutation, browser and release checks. |

## Review decisions

- The security review identified that redemption status handling on a spent token can affect linked entries before ownership validation. This endpoint verifies the current stored row without invoking redemption. The permission and revocation handlers require the exact managed presenter, stored application and verified family. Any failed manager write or missing persisted audit fails closed.
- The architecture review identified the need for durable assertion consumption before the parent mutation phase. A rejected assertion can already have a settled ledger transaction. Its exact checkpoint and sealed denial are verified through the existing publication checks. An authenticated success requires either the completed mutation or an explicit native invalid-token rejection.
- The API review identified empty Basic passwords on public clients and missing discovery metadata for signed proof algorithms. Public identification requires a form client ID without Basic. The issuer advertises RS256 for this endpoint.
- The test review identified independent positive controls, duplicate revocation across hosts and a late audit failure as necessary to distinguish revocation from an already inactive credential. The existing retirement, disablement, scope narrowing and replay checks remain in place.

## Local results

Using SDK 10.0.405, the full solution built with zero warnings or errors. The first seven PostgreSQL cases passed. The expanded selection passed all 32 cases across PostgreSQL and SQL Server with no skips. It included ManagedConsentHttpTests, KeyedMachineJourneyTests, PublicDeviceJourneyTests, KeyedWebJourneyTests, BrowserClientJourneyTests, NativeClientJourneyTests, MachineClientJourneyTests and ManagedOfflineTests. The browser client cases use the HTTPS protocol with real Origin headers. Hosted browser automation runs separately.

Run `dotnet build IdentityPlatform.slnx --no-restore`, `python3 scripts/check-static-analysis.py --self-test` and `dotnet test --project tests/aspire/IdentityPlatform.Administrator.Tests --no-build --no-restore --parallel none` with a separate `--filter-class` wildcard for each class above. The static gate and all three seeded negative controls passed after correcting the import order. The independent source reviews covered security, architecture, API behavior and test placement.

## Limits

No schema, management OpenAPI, browser administration client, dependency or operational rollout change. These checks do not establish external certification, production performance or revocation speed at offline JWT consumers.
