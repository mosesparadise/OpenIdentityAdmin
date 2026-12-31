# Contract dependency review

## Selected documentation viewers

Both viewers use private packages. The Scalar build combines Scalar.AspNetCore 2.19.0 and API Reference 1.77.0 with parse5 8.1.1 and entities 9.0.0. The Swagger build combines Swashbuckle.AspNetCore 11.0.1 with Swagger UI 5.34.1 and DOMPurify 3.5.1 and js-yaml 4.3.3. [Selected review](vendor/activation-review-2026-12-30.json) · [Scalar inventory](vendor/scalar219-parse5811-inventory.json) · [Swagger inventory](vendor/swagger5341-yaml433-inventory.json)

The [22 December selection](vendor/activation-review-2026-12-22.json) contained js-yaml 4.3.2, affected by [GHSA-2xrw-5p2q-h55j](https://github.com/advisories/GHSA-2xrw-5p2q-h55j). The 30 December selection replaces the emitted module in Swagger UI and updates the [separate build-time parser](generator-compatibility.md). The advisory query for the selected viewers returned only the existing Vite finding.

The [21 December assessment](vendor/activation-review-2026-12-21.json) identified [GHSA-wp8c-jm64-5g84](https://github.com/advisories/GHSA-wp8c-jm64-5g84) in Scalar's browser parser. The 22 December build replaces parse5 7.3.0 in both HTML consumers. All 13 mapped parser modules including the tokenizer preprocessor and four decoder modules match their pinned npm archives. The updated advisory query returned only the Vite finding. Swagger UI has no parse5 entry.

This review covers the opt-in Development viewer. The BFF accepts bodyless reads on fixed paths and rejects caller query selectors. Both specifications come from trusted host metadata and the configured Admin API, filtered by current permissions. Reassess any change to these trust boundaries. Independent assessment and release clearance remain open under NFR-01.

On 17 December 2026 the unchanged request returned [GHSA-p4f5-76q4-ffq7](https://github.com/advisories/GHSA-p4f5-76q4-ffq7) for Vite 8.3.4. This critical advisory concerns a network-exposed development server. The [Scalar reproduction](vendor/scalar177-reproduction/rebuild.py) invokes the standalone build. The [fixed graph](vendor/scalar-wrapper/graph.json.gz) has 2,945 modules and no Vite package module in the browser bundle. Vite contributes generated CSS and UMD output. The BFF serves the pinned resources through ASP.NET Core. Neither application lockfile installs Vite. The affected server is absent from this configuration. Keep the exact response under review and reassess any build, asset or hosting change. Use a patched release for any future Vite server.

The review covers 301 npm component versions, the two NuGet wrappers and both upstream NuGet identities. Run `python3 scripts/check_contract_supply_chain.py` after locked restore and contract-tool installation to check the selected evidence and repeat the advisory query. The contract tests compare the assets served by both middleware implementations to their reviewed assembly resources. [Third-party notices](vendor/selected-viewer-notices-2026-12-30.txt) · [NuGet advisory evidence](vendor/selected-nuget-advisories-2026-12-30.json)

The pinned Scalar version retains the reviewed license and attribution evidence. The Swagger rebuild starts from original 5.34.1 build inputs, updates the sanitizer and YAML parser, and packages the resulting assets under a project-specific NuGet ID. [Scalar replay](vendor/scalar-wrapper/README.md) · [Swagger replay](vendor/swagger5341-dompurify351/README.md) · [Middleware packaging](vendor/swagger-wrapper/README.md)

## Access and release

The default Admin API and Admin BFF hosts expose health endpoints. The protected documentation composition requires a current administrator session or a current bearer credential. Both generated documents are filtered by the reader's current permissions. The BFF gates both viewer pages and their scripts, styles and icons. It keeps credentials on the server and fetches only the configured Admin API document. [Composition review](vendor/protected-composition-review-2026-11-28.json) · [Feature verification](../../specs/026-managed-client-profiles/verification.md#t006-contract-and-http-verification)

A renderer upgrade requires a new inventory, source and notice review, current advisory assessment, and authenticated HTTP and browser verification. A presentation or routing change requires reassessment of the affected configuration. Production deployment and public release require separate authorization. The private generator toolchain has its own lock, license and notice obligations if it is distributed. [Development dependencies](npm-review.json)

## Earlier viewer reviews

The 12 October review assessed encoded viewer labels and extracted presentation policy. On 22 October the review covered three DOMPurify advisories at the configuration and versions then in use. The 26 October review covered sharing the configuration with generic BFF hosting. The 21 November review recorded two open findings in the former Swagger bundle containing DOMPurify 3.4.16. At those checkpoints the viewers were disabled. [12 October](vendor/configuration-review-2026-10-12.json) · [22 October](vendor/configuration-review-2026-10-22.json) · [26 October](vendor/configuration-review-2026-10-26.json) · [21 November](vendor/advisory-review-2026-11-21.json)

## Versioned browser contracts

The native `bff-v1.browser.json` export and generated TypeScript describe the explicitly composed browser routes, including the version-neutral `/bff/session` status handler. CI also exports the default, health-only hosts and the synthetic management fixtures. The protected browser and Admin documents use the generators in their respective hosts. [Integration guide](../../specs/026-managed-client-profiles/quickstart.md#read-the-versioned-management-contracts)

## Generator matcher remediation

The generator compatibility review binds the fixed matcher, nested parser and exact single-import adaptation. Preparation runs after an ignore-scripts install. The supply-chain check verifies the adapted bytes and the current npm audit. [Compatibility review](generator-compatibility.md)
