# Scalar and Swagger UI in the administrator workspace

## Scope and acceptance

FR-16 and NFR-14 require two documentation viewers for the versioned management APIs. The signed-in user of the opt-in Development demo can open either viewer from the workspace, select Browser BFF v1 or Downstream Admin API v1, and read the operations their current grants permit. The BFF serves the UI assets and both documents on its own origin. The downstream API and BFF each own their native contract. [Approved contract design](../../docs/approved-v0.2/04-data-api-contracts.md) · [Operator walkthrough](../026-managed-client-profiles/quickstart.md#read-the-versioned-management-contracts)

## Delivery tasks

- Expose Scalar and Swagger UI from the signed-in workspace when documentation is enabled. Exercise both links in the deployed local demo.
- Preserve the current authentication, permission filtering, read-only controls and asset allowlist. Exercise both viewers and both documents with the existing protected-viewer tests.
- Pin DOMPurify 3.5.1 inside the Swagger UI bundle. Preserve the official Swashbuckle middleware implementation and bind the project-built package, its resources and their licenses to the selected inventory.
- Verify locked restore, the native asset and contract tests, live dependency audit, frontend build and deployed browser matrix. The pull request records the hosted results.

## Maintaining the private package

Review future upstream Swashbuckle packages against the shipped resource bytes and their component inventory. When an upstream package includes a reviewed sanitizer fix, replace the local package and regenerate its locked dependency, resource and notice evidence together. [Browser bundle rebuild](../../eng/contracts/vendor/swagger5341-dompurify351/README.md) · [Middleware package](../../eng/contracts/vendor/swagger-wrapper/README.md)

## Verification on 4 December 2026

- Two clean webpack builds produced identical JavaScript. Only `dist/purify.es.mjs` changed among the 1,514 third-party inputs.
- Independent middleware package builds produced the same SHA-256. The full solution restored in locked mode. The BFF Release publish included both renderer assemblies and the selected notices. A Docker build-context check verified the package and notices reach the local demo build.
- The npm registry returned an empty response for the 301 component versions. The NuGet vulnerability check covered all 33 solution projects. The license inventory covered 265 NuGet package versions.
- The pinned frontend toolchain rebuilt seven workspace assets. All 159 UI tests passed. The CI browser setup uses the signed Ubuntu archives already exercised on the account-editor branch. Ten provisioning tests passed.
- All 65 native contract cases passed, including byte checks on all five served vendor assets. The contract check regenerated the five documents without drift and passed all 47 Node compatibility cases. All 26 targeted workspace host tests passed.
- Seven browser contract cases passed in each of local Chromium and WebKit. Local Chromium used the installed system engine. The hosted workflow supplies the pinned browser builds.
- The first hosted secret scan flagged the SHA-256 assigned to the upstream OAuth configuration filename in the source manifest. The manifest now labels the path and digest separately. The source scan passed and the revised recipe reproduced the same package bytes.
- Deployed LocalDemo verified both viewer links on PostgreSQL and SQL Server. The hosted Chromium/WebKit contract partitions also passed. Independent review added coverage for opening the workspace links before switching contracts and withdrawing a grant in the protected browser fixture. Its first hosted run exposed the difference between the standalone sign-in landing and the Overview landing. The updated fixture checks the workspace heading, the exact landing URL and the authenticated status document. The SQL Server/WebKit sample also waits for its specific profile confirmation after the successful response.
- An isolated browser check with the real Swagger bundle and BFF document reproduced a second fixture issue. Freezing the browser clock prevented the expanded operation from rendering its Responses table. Setting the browser to the fixture time while letting it advance rendered the heading and response rows. The protected browser test uses this advancing clock and still checks the original server ticket expiry.
