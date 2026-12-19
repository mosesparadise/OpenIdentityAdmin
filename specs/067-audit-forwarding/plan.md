# Design and verification

Use the existing acknowledged-page query, journal projections and no-follow reader. Stage a single verified page with explicit byte limits, release database readers and directory handles, then contact only the local receiver. Compare a strong content tag on every acknowledgement. HEAD reconciles without sending a document. PUT is create-only or identical replay. Never mark downstream progress in the local dispatch ledger.

Use the .NET HTTPS stack with separate ephemeral TLS identities. Rehearse on a Kestrel loopback listener with a private persistent directory and restart it to check receipt recovery. Inject rejected credentials, redirects, wrong acknowledgements, duplicate writes, local damage, a lost reply and temporary outages. Run the same cases against managed PostgreSQL and SQL Server. Production hosts and the browser remain unchanged. Review feature boundaries, authentication, resource limits, privacy and test coverage.
