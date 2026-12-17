# M07-C · Client token revocation

FR-09, FR-03, NFR-02 and NFR-08 under approved v0.2 §03 and A-012. An enabled managed application can surrender one of its own current access tokens, or end one offline authorization using its current refresh token. Native and device clients identify themselves and must possess the token. Browser clients also require their exact registered origin. Confidential applications use their existing Basic or signed assertion method. Disabled, retired, system and resource-only registrations have no client cleanup permission here. Existing administrator withdrawal remains available.

A token of another client, unknown token, wrong type, stale token or repeat request has the same result as success for an accepted caller. A hint never grants authority. Storage uncertainty must fail closed. No wider UserInfo, logout, schema changes, credential recovery or production deployment.
