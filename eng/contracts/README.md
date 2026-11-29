# Contract dependency review

## Selected documentation viewers

Scalar.AspNetCore 2.19.0 embeds Scalar API Reference 1.77.0. Swashbuckle.AspNetCore.SwaggerUI 11.0.1 embeds Swagger UI 5.34.1 with DOMPurify 3.4.17. Independent builds reproduced the shipped JavaScript from both packages. For Swagger, the emitted module graph identifies the components in the actual bundle. The published source map differs from that bundle. For Scalar, the rebuilt JavaScript and the entire source map matched. [Scalar inventory](vendor/scalar219-bundle-inventory.json) · [Swagger inventory](vendor/swagger5341-bundle-inventory.json)

The component review covers 301 exact npm identities and both NuGet wrappers. The selected inventory records source and license evidence. The aggregate notice file includes the terms and attributions for the distributed assets. The 29 November 2026 registry query returned zero advisories for the selected versions. Run `python3 scripts/check_contract_supply_chain.py` after the locked restore and contract-tool installation to verify the approved inputs and repeat the advisory query. CI checks the bytes served by the actual vendor middleware against the decoded assembly resources. [Review](vendor/activation-review-2026-11-28.json) · [Notices](vendor/selected-viewer-notices-2026-11-28.txt)

Scalar 2.19.0 is the newest examined 2.x release before the introduction of a dependency whose published license and attribution evidence could not be reconciled. The upstream NuGet advisory affecting older Swagger packages applies to releases below 6.3.0. The query returned no advisories for the selected Scalar wrapper. The two replay packets preserve the archive identities, emitted module records and build steps. [NuGet advisory evidence](vendor/selected-nuget-advisories-2026-11-29.json) · [Scalar replay](vendor/scalar177-reproduction/rebuild.py) · [Swagger replay](vendor/swagger5341-reproduction/README.md)

## Access and release

The default Admin API and Admin BFF hosts expose health endpoints. The protected documentation composition requires a current administrator session or a current bearer credential. Both generated documents are filtered by the reader's current permissions. The BFF gates both viewer pages and their scripts, styles and icons. It keeps credentials on the server and fetches only the configured Admin API document. [Composition review](vendor/protected-composition-review-2026-11-28.json) · [Feature verification](../../specs/026-managed-client-profiles/verification.md#t006-contract-and-http-verification)

A renderer upgrade requires a new inventory, source and notice review, current advisory assessment, and authenticated HTTP and browser verification. A presentation or routing change requires reassessment of the affected configuration. Production deployment and public release require separate authorization. The private generator toolchain has its own lock, license and notice obligations if it is distributed. [Development dependencies](npm-review.json)

## Earlier viewer reviews

The 12 October review assessed encoded viewer labels and extracted presentation policy. On 22 October the review covered three DOMPurify advisories at the configuration and versions then in use. The 26 October review covered sharing the configuration with generic BFF hosting. The 21 November review recorded two open findings in the former Swagger bundle containing DOMPurify 3.4.16. At those checkpoints the viewers were disabled. [12 October](vendor/configuration-review-2026-10-12.json) · [22 October](vendor/configuration-review-2026-10-22.json) · [26 October](vendor/configuration-review-2026-10-26.json) · [21 November](vendor/advisory-review-2026-11-21.json)

## Versioned browser contracts

The native `bff-v1.browser.json` export and generated TypeScript describe the explicitly composed browser routes, including the version-neutral `/bff/session` status handler. CI also exports the default, health-only hosts and the synthetic management fixtures. The protected browser and Admin documents use the generators in their respective hosts. [Integration guide](../../specs/026-managed-client-profiles/quickstart.md#read-the-versioned-management-contracts)

## Generator matcher remediation

The generator compatibility review binds the fixed matcher, nested parser and exact single-import adaptation. Preparation runs after an ignore-scripts install. The supply-chain check verifies the adapted bytes and the current npm audit. [Compatibility review](generator-compatibility.md)
