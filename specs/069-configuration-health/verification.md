# Managed configuration verification · 19 December 2026

[Specification](spec.md) · [Tasks](tasks.md) · [Operator procedure](../../docs/operations/configuration-health.md) · [ASVS 5.0.0 register](../../docs/assurance/asvs-5.0.0.csv)

## FR-13 diagnostic coverage

The [host scenarios](../../tests/backend/IdentityPlatform.Host.Tests/Features/Configuration/ConfigurationHealthTests.cs) use independent expected outcomes. The [provider scenario](../../tests/persistence/IdentityPlatform.Persistence.Tests/Features/ProviderCompatibility/ConfigurationHealthTests.cs) checks all five rules together. ASVS references identify related controls. Diagnostic evidence alone cannot establish authorization server compliance.

| Task | Host test ID prefix | Evidence and related controls |
| --- | --- | --- |
| CH01 | Given_CodeProfile, Given_LogoutEndpoint, Given_NonInteractiveProfile | Exact callbacks, native host restrictions, duplicates, missing or unexpected destinations and independent logout returns. V10.4.1 |
| CH02 | Given_CodeProfile, Given_HybridPermission, Given_NonInteractiveProfile | Proof requirement on code clients even without a stored grant, and unexpected code or hybrid permissions on exempt profiles. V10.4.6 |
| CH03 | Given_MixedScopeReferences | Exact assignments, duplicates, reserved names and machine restrictions. The database cases change scope status, audience availability and spelling independently. V10.4.11 |
| CH04 | Given_CredentialedProfile | Both kinds of credential, expiration at equality, either clock ahead and unrepresentable time. Public profiles have no expiry requirement. V10.4.10 |
| CH05 | Given_LifetimeOverride, Given_UnusableLifetime | All seven supported ceilings and a single excess tick, invalid durations, duplicate or unknown lifetime keys. V10.4.3 and V10.4.8 |
| Command | Given_HealthOperation, Given_UnsafeOptions, Given_AmbiguousMetadata | Platform-only composition, stable operation and page, invalid or orphaned settings, oversized arrays and broken identities. NFR-08 |

## NFR-02 and NFR-08

Run the following from a restored checkout with the pinned SDK, Docker and the test images available.

```sh
dotnet test --project tests/backend/IdentityPlatform.Host.Tests --filter 'FullyQualifiedName~ConfigurationHealthTests'
dotnet test --project tests/persistence/IdentityPlatform.Persistence.Tests --parallel none --filter 'FullyQualifiedName~ConfigurationHealthTests'
```

`Given_ConfigurationDrift_When_CheckingPlatform_Then_OnlyCurrentManagedFindingsAreReported` uses the pinned [PostgreSQL 18 and SQL Server 2022 fixture](../../tests/persistence/IdentityPlatform.Persistence.Tests/Features/ProviderCompatibility/ManagedSchemaFixture.cs). The executable rejects the predecessor schema without upgrading, leaves the current Platform snapshot unchanged and works with an unusable session connection. A SQL interceptor checks the transaction and excludes application secret, key set and arbitrary property columns. Synthetic canaries and exact JSON comparison constrain output. Both runs exercise correction, disabled and retired policies, mixed-case reserved clients, two nonempty pages, an empty page, invalid configuration and cancellation.

The focused host run passed 406 cases, including 47 new cases. Both database cases passed without skips after the collation fix. Native discovery matched 2,645 host cases and 55 persistence cases per provider. The 17 test selection and evidence tool suites passed 257 tests.

## Review dispositions

- Architecture review identified drifted bindings. Management reads, edits and the diagnostic now share the reserved client check. The provider regression runs before pagination so row order cannot mask the failure.
- Security review identified hybrid response permissions and out-of-range expiry. Both have permanent host regressions.
- Test review prompted separate clock and watermark cases, a database projection check and the predecessor schema drill. The first SQL Server run also exposed incompatible native and product collations. Both system binding comparisons now use the provider's explicit ordinal collation.

The command observes one page at a time. Durable deduplication, cross-page issue resolution, scheduled workers and dashboard authorization remain separate M08-B work. No credential validity, production capacity, external assessment or certification claim follows from these tests.
