# Administrator frontend

The React and TypeScript administrator workspace lives in `IdentityPlatform.Admin.Ui`. It calls the Admin BFF using a same-origin session cookie. The workspace and the issuer’s Razor authentication pages share the design tokens in this directory.

`IdentityPlatform.Admin.Contracts` generates browser types from the native BFF OpenAPI document. To read the Browser BFF and downstream Admin API contracts, sign in to the Development local demo and open Scalar or Swagger UI. Both viewers use the same permission-filtered documents. [Workspace setup](../../README.md#run-the-visible-local-workspace) · [Management contracts](../../specs/026-managed-client-profiles/quickstart.md#read-the-versioned-management-contracts)
