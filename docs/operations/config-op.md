# Private Config OP runner

[Certification sequencing](../amendments/A-001-certification-sequencing.md) keeps Basic OP blocked. The reviewed release does not supply mandatory PKCE throughout that plan. Keep S256 and administrator PAR enabled. Config OP checks discovery independently. A successful private run still requires review and cannot establish certification.

## Pinned inputs

- [Official Config OP plan at the reviewed source revision](https://gitlab.com/openid/conformance-suite/-/blob/11999aad62ec292f36101410d9d5b761d44903ff/src/main/java/net/openid/conformance/openid/OIDCCConfigTestPlan.java) and [module](https://gitlab.com/openid/conformance-suite/-/blob/11999aad62ec292f36101410d9d5b761d44903ff/src/main/java/net/openid/conformance/openid/OIDCCDiscoveryEndpointVerification.java)
- [Official registry release-v5.3.2 tag record](https://gitlab.com/api/v4/projects/4175605/registry/repositories/11250451/tags/release-v5.3.2). Use the exact image reference below. The tag record gives a digest and no build revision. Record the reviewed source separately from the image.

```text
registry.gitlab.com/openid/conformance-suite@sha256:c795df1b151e0c2f2e40f17a2470991cc38bc91628449e9bb090e2372fe8b822
```

## Isolated local or CI execution

1. Use a fresh, dedicated Linux runner with Docker, Python 3, a clean checkout and the normal restored .NET and Aspire prerequisites for the administrator provider tests. Keep suite storage and artifacts private and ephemeral. Never give an untrusted pull request suite credentials.
2. Provision the pinned unmodified suite server as container `identity-config-op` with disposable MongoDB and a TLS front end at `https://localhost:8443`. The server must see the runner's loopback HTTPS ports for the lifetime of each fixture. Use a shared network namespace on an isolated machine. Default container bridge networking treats localhost as the container itself. Verify independently that the TLS front end routes exclusively to that container and the suite is using the intended trust store. The image check and API version check alone cannot attest that routing.
3. Trust the test issuer certificate in the suite JVM and the private suite CA in Python. Verify hostnames in both directions. If API authentication is enabled, set `CONFIG_OP_TOKEN_FILE` to a protected file containing the private runner token. Do not use the hosted service, disable TLS validation or forward fixture ports publicly.
4. Run the command below. Prepare the [versioned profile](../../specs/079-assurance-evidence/candidate.md) and record its independently reviewed SHA-256. Set `CONFIG_OP_OUTPUT_DIRECTORY` to a new directory under a protected parent outside the checkout. Keep the saved identifiers private. The runner builds and executes the filtered discovery scenario serially. Each temporary issuer invokes the runner for its exact resolved HTTPS address. Ordinary test runs leave the optional plan disabled.

```sh
export CONFIG_OP_CONFIGURATION_SHA256="${EXPECTED_CONFIGURATION_SHA256:?}"
export CONFIG_OP_OUTPUT_DIRECTORY="${PRIVATE_EVIDENCE_ROOT:?}/new-config-run"
python3 scripts/config_op.py
```

The runner creates one private `oidcc-config-certification-test-plan` instance per store and executes its single `oidcc-discovery-endpoint-verification` module with discovery and static client registration. It requires matching identities, release, configuration and variant, a finished passing result and condition evidence without warnings, failures or review flags. It never creates a publication or certification package. A timeout or missing provider receipt fails the run. Inspect the restricted suite logs before any new run. The normal CI assurance job runs only synthetic controls for the runner.

## Evidence and release boundary

Retain the private JSON receipt, product commit, actual .NET and OpenIddict versions, container and TLS deployment manifest, exact plan configuration and protected unmodified suite exports. Review all conditions, including informational skips, against applicable requirements. A skipped requirement remains open. Avoid putting reports, credentials or logs in source control or public CI artifacts. Destroy disposable data after the approved evidence transfer. M09-D still requires the actual declared release configuration, both provider variants, supported Basic OP compatibility, independent review and the separate external approval process.

## Terminal and condition checks

Reproduce the offline contract with `python3 scripts/test_config_op.py`. The source review uses the pinned [module lifecycle](https://gitlab.com/openid/conformance-suite/-/blob/11999aad62ec292f36101410d9d5b761d44903ff/src/main/java/net/openid/conformance/testmodule/AbstractTestModule.java), [event writer](https://gitlab.com/openid/conformance-suite/-/blob/11999aad62ec292f36101410d9d5b761d44903ff/src/main/java/net/openid/conformance/logging/DBEventLog.java) and [private log API](https://gitlab.com/openid/conformance-suite/-/blob/11999aad62ec292f36101410d9d5b761d44903ff/src/main/java/net/openid/conformance/logging/LogApi.java).

The module can enter `WAITING` while it finishes. Require both a finished passing info response and a single module `FINISHED` event with `testmodule_result` equal to `PASSED`. Events belong to that test, have distinct IDs and appear in timestamp order. Millisecond ties are allowed. Later events, contradictory results and summary-only evidence fail the check.

The runner requires successes from nine named sources covering discovery retrieval, HTTP status, JSON content type, discovery URL, issuer, key retrieval, static-client grant types, HTTPS endpoints and the challenge-method array. It compares the observed URL, issuer and integer status with the fixture. The product additionally requires the retrieved document to advertise exactly `["S256"]`. The suite's [array check](https://gitlab.com/openid/conformance-suite/-/blob/11999aad62ec292f36101410d9d5b761d44903ff/src/main/java/net/openid/conformance/condition/client/EnsureServerConfigurationCodeChallengeMethodsSupportedIsAnArray.java) allows weaker metadata. Keep the separate enforcement tests.

Treat these nine checks as a minimum. Compare the entire protected log with the applicable module and sequence conditions. Review each `INFO` event in the receipt's `informational` count for omissions or optional skips. That count includes no successful condition credit. A missing condition outside the minimum still requires manual review. The runner does not authenticate downloaded exports or establish coverage of all optional branches.

## Bind the native executions

Run `python3 scripts/test_assurance_receipts.py` for offline checks. Use `python3 scripts/config_op.py` only with the prerequisites above. A successful run saves `receipt.json`, `discovery.trx` and both private info and log responses for each provider together in the requested new directory. No identifiers are printed. Preserve all six files in protected custody. Treat partial output as incomplete and use a fresh destination for a new authorized run.

The runner selects [one native theory](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/ManagedApplications/ManagedInteroperabilityTests.cs) with exactly two passing executions. The [fixture](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/ManagedApplications/ManagedDiscovery.cs) checks the loaded issuer assembly version against the expected Git commit. It supplies the provider and ephemeral TLS issuer to the callback. The callback checks a clean unchanged checkout around each plan. A new invocation identifier and the commit go into each provider record, with distinct plan and test IDs. Serial fixtures may reuse a loopback address.

The native test records product, runtime and OpenIddict Server versions alongside the provider, commit and SHA-256 of its callback receipt in its own TRX output. To reproduce the digest, encode the provider entry as UTF-8 JSON with sorted keys, compact separators and ASCII escapes. The runner reconciles those markers with the exact provider rows, method, assembly, result counters and execution IDs. It retains the digest of the original TRX. The callback has 210 seconds including the plan polling budget. The outer runner limits the native process group to 900 seconds. Inspect the private runner for resources requiring cleanup after any interruption.

These checks detect stale, swapped and incomplete records. They rely on an isolated trusted runner, clean build inputs and custody of unmodified artifacts. They cannot establish provenance against a compromised host. Ordinary CI has no Config OP callback enabled. Its passing database tests alone cannot supply these receipts.
