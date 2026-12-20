# Implementation plan

Use .NET 10 and the current authenticated management stack. Keep native credential ownership in AuthServer. Project a bounded public record and atomically replace a fixed file in dedicated private storage after startup and every five minutes. Accept observations for less than fifteen minutes. Admin.Api checks the configured issuer and derives validity at read time under existing live authority. Admin.Bff verifies the result before forwarding. Regenerate the browser contract and use the existing console. No new packages, schema, grant or public protocol routes.

Review architecture and threat boundaries before projection, API compatibility before client generation and keyboard and failure states before browser verification. Test through real HTTPS with both stores. Keep production access and independent release assessments separate.
