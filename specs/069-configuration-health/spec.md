# M08-B · Managed application configuration health

[Approval](../../docs/approval.md) · [FR-13 and NFR-02/08](../../docs/approved-v0.2/00-prd.md) · [Roadmap](../../docs/roadmap.md)

An operator needs to identify misconfigured applications without altering registrations or obtaining their credentials. A fresh, bounded read must show each failing rule once per application, with an exact record reference. Reevaluating a corrected application must stop reporting it.

| Task | Condition and expected result |
| --- | --- |
| CH01 | Check canonical callback and logout destinations, including profile-specific native restrictions. Detect callbacks on profiles that do not allow them. |
| CH02 | Require the explicit PKCE requirement for managed authorization-code clients, even with issuer-wide S256 enforcement. Exempt machine and device grants unless they advertise code flow. |
| CH03 | Reject invalid or duplicate scope names, missing or disabled dependencies, ordinal aliases, inconsistent resource bindings and identity scopes on machine clients. |
| CH04 | Report expired shared-secret and approved-key credentials at the expiry second or later. Account for the stored time watermark. Never request credential material. |
| CH05 | Compare native lifetime overrides with the issuer ceilings. Distinguish excessive settings from malformed or unsupported lifetime data. |

## Clarifications

Scan all seven managed application profiles, including disabled applications that can be re-enabled. Exclude permanently retired registrations. Native-only and system registrations have different policy owners. This is an operator diagnostic on the Platform database. No new user permissions, API or UI, protocol decisions, data mutations or automatic repairs. Missing source, invalid command options, cancellation and storage failure must never produce a clean report. Durable issue history, dashboards and scheduled worker lifecycle remain separate M08-B tasks.
