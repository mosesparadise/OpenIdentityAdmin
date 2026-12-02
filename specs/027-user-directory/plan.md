# Delivery plan

Use the existing Identity store and registered username normalizer. The reader orders by normalized name and opaque ID with provider-specific ordinal collation, performs paging in the database and projects a bounded page. Treat search characters literally. Return the enabled flag directly from the Identity user. Reading rows requires no joined administrator enrollment and requires no schema migration.

Bind the management read to the existing fixed administrator client and native read transaction. Evaluate `users.read` from the caller’s persisted role grants. Limit the observation to the earliest signed token expiry, native token expiry and source-session expiry. Retain bounded response and cleanup behavior if a dependency stalls.

Expose `GET /api/v1/users` and `GET /bff/api/v1/users` under the same activation conditions as the existing catalogue. Give each endpoint its own operation ID. The BFF sends its server-held credential only to the configured administrator API and validates the public response against its schema and current browser lifetime. Regenerate the browser bindings from the native contract and exercise the normal React entry point at `/users`.

Verify allowed and forbidden roles, permission loss, disabled and unenrolled targets, literal prefix search, paging, response shape and expiry against real providers. Verify both browser engines, the deployed shell route, filtered documentation, native OpenAPI, generated TypeScript, unchanged compatibility baselines and module coverage floors.
