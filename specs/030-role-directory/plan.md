# Role directory delivery plan

Expose versioned collection reads at `/api/v1/roles` and `/bff/api/v1/roles`. Evaluate persisted role grants in the existing API read transaction, validate the bounded Identity catalogue, normalize search using Identity and apply ordinal ordering. Use exact reserved-role names after governance validation. The BFF validates response fields and bounds, rechecks its original session and narrows the response lifetime.

Publish the grant on both native OpenAPI operations. Generate the React types from the BFF contract and reuse the existing collection controller for search, paging and stale-response disposal. Serve `/roles` through the existing Development shell. The change needs no database migration or new grant.

Verify the actual API and cookie proxy on PostgreSQL and SQL Server, the protected API documents, the Chromium and WebKit workspace journeys and the deployed local demo. Run existing contract, accessibility, supply-chain and coverage gates.
