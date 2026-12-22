# Scalar remediation evidence, 22 December 2026

[Requirements](spec.md) · [Tasks](tasks.md) · [Package replay](../../eng/contracts/vendor/scalar-wrapper/README.md) · [Selection](../../eng/contracts/vendor/activation-review-2026-12-22.json)

## T001 and T002 · NFR-01, NFR-14

Replayed Scalar API Reference 1.77.0 from the pinned source and workspace inputs. The release script, map and normalized graph matched. Two fresh fixed builds produced the same package SHA-256, `5c5e0a2affd955b77aac2d7bb408dbae61b2c68b499b1874e3e048d8314e2fb0`. A further replay verified the final build script's source map, graph and full package comparisons. The fixed graph contains 2,945 modules. All 13 parser and four decoder sources match their pinned archives. Unaffected mapped inputs, including duplicates, are unchanged. The parser, decoder and middleware license texts retain their previous hashes.

Architecture review confirmed all seven lockfiles, assembly resources, archive, mapped inputs and attribution. Its suggestions led to documenting the compression toolchain and verifying the complete fixed source map digest. Security review confirmed the rebuild bindings, fixed tokenizer, absence of the Vite server from the graph and unchanged protected endpoints. Those reviews covered sources and evidence. Independent release assessment remains open.

## T003 · NFR-01, NFR-14

- Locked restore and solution build with .NET SDK 10.0.405 passed without warnings. `dotnet package list --vulnerable --include-transitive --format json --output-version 1` and the project validator covered 33 projects. The license check passed for 287 package versions in all 33 tracked lockfiles. A local ignored provider comparison workspace contains older locks, so the license check used a clean export of the index.
- `python3 scripts/check_contract_supply_chain.py` verified 76 contract tool entries, selected packages, notice bytes and live npm and NuGet results. The 301-version viewer query returned only the build-time Vite advisory. The [review](../../eng/contracts/README.md) records the restricted scope.
- `PYTHONPATH=scripts python3 -m unittest scripts/test_contract_supply_chain.py` passed all 10 cases. The new parser test rejects stale or mixed versions, missing preprocessor, missing inputs, decoder drift and disagreement with the advisory inventory. Test review led to permanent controls for missing packaging sources and findings against either Scalar package identity.

## T004 · FR-16, NFR-01, NFR-14

- `python3 scripts/verify_contracts.py core` passed 65 cases, the two actual host exports, five contract comparisons, TypeScript checks, Node controls and supply-chain checks. The first export stopped on a disallowed socket trace. Its temporary trace was unavailable after exit. Repeating both traced commands showed only the permitted datagram allocations. The complete rerun passed without changing the guard. The initial cause remains unconfirmed.
- The API contracts project filter `FullyQualifiedName~Features.Documentation|FullyQualifiedName~ConfiguredViewerTests` passed 38 cases each on Chromium and WebKit. This includes ReviewedRendererAssetTests for packaged and served resource parity.
- The Aspire administrator filter `FullyQualifiedName~ProtectedViewerBrowserTests` passed both PostgreSQL and SQL Server cases on Chromium and WebKit. Each case exercised authenticated Scalar and Swagger UI, both contracts, permission withdrawal, ticket expiry and direct asset denial. No skips. Local scope excludes Firefox, independent release assessment and public deployment.
