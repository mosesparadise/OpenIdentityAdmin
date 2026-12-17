# Managed PAR verification

## Acceptance evidence

| Work and control | Scenarios and observable result |
| --- | --- |
| PA01 · FR-02 | The editor's new-form and clone tests compare the submitted policy with the returned registration and reject silent changes. ApplicationCloneTransportTests checks the protected, keyed and shared-secret projections. ApplicationCloneHttpTests exercises the direct API and authenticated BFF, disabled clone and persisted source on each database. |
| PA02 · FR-09 | ManagedJourneyTests.Given_TwoGenuinelyCreatedManagedClients… uses an isolated HTTPS client with Basic authentication. ManagedParEvidence checks a no-store 201, exact JSON fields, finite lifetime and absence of redirects and cookies. Invalid secrets, nested references and authenticated clients without the permission fail. |
| PA03 · FR-09 | The same journey exercises two direct clients and then a direct and a PAR-required client. It swaps references and codes in both directions and completes the original human sign-in, consent, PKCE and credential exchange. CompeteAsync requires one protected sign-in redirect and one cookie-free local rejection for concurrent browsers. |
| PA04 · FR-02 / FR-09 | RequireBoundariesAsync checks a spent reference, direct bypass and unchanged state after denial. BindOnceAsync rejects overrides, tampering, repeated presentations and foreign browsers. StaleAsync disables and re-enables the client and checks rejection at the exact five-minute deadline. |
| PA05 · NFR-08 / NFR-09 | ApplicationConsentBrowserTests reviews the PAR choice before restoring the default and completing the existing cancellation journey. The generated v1 contract and compatibility tests cover optional input and projection. See the [operator procedure](../../docs/operations/administrator-accounts.md#require-pushed-authorization-for-a-confidential-web-application). |

## Review decisions

Architecture and security review kept the paired permission and requirement in native registration metadata. The issuer checks the native request type, current client, credential and policy under governance. It clears the Basic secret from the request before token generation. An unclaimed push reserves capacity without a browser cookie. The first browser claim uses a conditional update under the original deadline. The interaction observation time advances before counting active browser slots.

API and test review led to an optional generated field, explicit rejection on incompatible profiles, visible clone inheritance and separate checks for pending reuse, final replay and competing browsers. Hosted Chromium caught a keyed-web request shape mismatch. ApplicationCreate now omits the default false value on serialization, including when nested in keyed registration. ApplicationEditorPublicKey.RequireCreatedAsync retains its exact wire comparison. The lifecycle mutation fixture includes the new descriptor projection in both the control and the mutant. It still removes the same enabled checks.

## Local and hosted evidence

Local checks use .NET SDK 10.0.405, the isolated PostgreSQL and SQL Server fixtures and the pinned frontend toolchain. Six HTTPS issuer and cloning cases plus the two Chromium administrator journeys passed across both providers. The management document tests, 48 browser contract tests, regeneration check, 190 UI tests and contract supply chain check passed. No schema or dependency changes were needed.

Use the exact pull request head for hosted provider, browser, coverage, mutation and packaging acceptance. This work covers the managed shared-secret web option only. It makes no release, conformance or production deployment claim.
