# Remediate the embedded Scalar HTML parser

[FR-16, NFR-01 and NFR-14](../../docs/approved-v0.2/00-prd.md) · [Approved baseline](../../docs/approval.md)

The opt-in documentation viewer must serve a fixed parse5 implementation for GHSA-wp8c-jm64-5g84. Keep both readers, their routes, local assets, authentication, authority filtering, CSP and generated API documents intact. No production activation or release approval.

The dependency check must detect a stale parser, unreviewed source, package or response. Supply reproducible bundle, manifest, third-party notices and live advisory evidence. Verify actual HTTP bytes against the reviewed embedded resources.
