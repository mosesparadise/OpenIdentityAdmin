# M07-B · Required pushed authorization

FR-02, FR-09 and the v0.2 protocol security and verification plan, subject to A-001.

An administrator can require authenticated PAR at creation for a managed confidential web client using HTTP Basic. The omitted option retains direct code/S256. Other profiles and the fixed BFF remain isolated. OpenIddict validates the push and returns only its opaque reference and finite lifetime. The first browser presentation must match the client and immutable request. It binds one browser, then requires normal password, MFA and consent. Direct access for a required client, expired or replayed references, altered requests and foreign browsers must not grant authority.
