# Account disablement verification

Architecture review identified the pilot login race and provider-dependent subject comparison. Test review identified the need for an unaffected control session, rollback, and a real credential obtained before disablement.

| Requirement | Executable evidence |
| --- | --- |
| FR-05, NFR-11 | `AccountDisablementHttpTests` obtains a real pilot cookie and authorization code. The provider theory injects an audit failure, uses the session again, then races one API and one BFF disable using the same ETag. It checks denial of silent sign-in and code exchange after commit, both rotated stamps and the reason-coded audit. Standalone tokens, redeemed history, a padded subject and another user's session serve as controls. |
| FR-05, FR-11 | `AccountEditorAuthorityTests` exercises protected targets and expiry. The dedicated native theory removes the disable grant from an editor, then exercises the disable grant without directory or profile access. |
| FR-11, FR-16 | The host contract assertions cover the independent grant, data fields, conditional write, MFA and browser proof. The same permission-filtered documents supply Scalar and Swagger UI. |
| NFR-12 | The shared Users browser journey cancels, restores keyboard focus, submits the reviewed version and rereads the directory. The browser client test covers an ambiguous outcome, a different target and a stale receipt without an automatic retry. |

Local checks passed for the generated browser bundle and UI inventory, all 47 contract-tooling cases, five compatibility comparisons against main, all 93 matrix-selection controls and the complete 3,185-case native administrator discovery inventory. Hosted acceptance is pending.

All 94 core cases, five architecture cases and 65 non-browser contract cases passed locally. Both local Aspire provider cases stopped during bootstrap before reaching the endpoint. The first hosted run identified one import-order issue and three unused directives. The follow-up corrects those diagnostics and checks the silent-login callback directly so an unexpected redirect fails promptly.

The first PostgreSQL interaction race timed out because both password completions needed the exclusive protocol gate before reaching their conditional interaction update. Login now claims the interaction first, then conditionally locks the enabled Identity row and checks the exact original stamp before inserting a session. Disablement updates that same row before sweeping sessions. The existing two-writer rendezvous and all of its assertions are preserved.

The issuer replay probe also caught additional acquisitions of the global exchange gate during login and code creation. Both admission points now take the per-account lock and leave the original token validation and generation gate count intact. The provider scenario additionally submits the previously working password from a fresh browser after disablement and requires denial without issuance of a session cookie.

The complete PostgreSQL Accounts job passed. The SQL Server Accounts process reached its 660-second deadline before producing a complete report. The existing runner now executes the 58 authentication and 18 administration cases as two bounded invocations inside each provider's Accounts job. Native discovery verifies that their disjoint union exactly matches all 76 reviewed cases. Both reports and their coverage remain required.

The next hosted run passed all 76 Accounts cases on each provider, both issuer boundary suites and both deployed LocalDemo jobs. Local discovery confirmed that Authentication and Administration select exactly 58 and 18 cases per provider. The SQL Server Chromium sample passed its sign-in and protected resource checks, then failed on its first navigation to the fresh disposable sample. The browser reported an unclassified navigation error. A fresh full run is required for acceptance. [Provider and sample run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47654635761) · [Sample result](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47654635761/job/146098335766)

On the fresh full run the SQL Server Chromium restart passed. The SQL Server WebKit sample reached the clone editor, cancelled it and restored focus, then timed out waiting for the reopened form. The test now activates the focused Clone button with Enter and checks the status and ETag of the real assignment read before checking the form heading. It still requires cancel focus, the re-opened form, a single clone submission and the complete client and API journey. [WebKit result](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47656467783/job/146104101293)
