# Delivery plan

Reuse the Platform Identity store, its registered user manager, normalizer and concurrency handling. Store profile changes in the existing user columns. Keep private detail reads independent of directory search. Limit profile observations by the caller’s existing authority lifetime.

Expose create, detail and update operations under `/api/v1/users` and the corresponding same-origin BFF routes. Both contracts bind the operations to the fixed `users.write` permission. The editor uses a representation version supplied in an HTTP ETag. A replacement carries that version in If-Match. Include a dedicated antiforgery proof on browser mutations and keep native bearer credentials inside the BFF.

Serialize profile writes with the existing governance and authority checks. Verify a current client, actor, session, token, persisted grants, recent MFA and target eligibility at the mutation boundary. Preserve the Identity distinction between username normalization and email confirmation. Commit the native Identity change and its minimal audit event together.

Generate the browser bindings from the native BFF document. Integrate editing in the existing Users workspace. Verify authorization independently over direct HTTP and the BFF, then exercise the rendered forms in the deployed shell. Use disposable accounts and inspect stored results on both providers. Review module coverage, required job evidence, and final source revision before marking delivery accepted.
