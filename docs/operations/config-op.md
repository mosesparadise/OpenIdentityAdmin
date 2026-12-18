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
4. Run the command below. Keep the returned identifiers private. The runner builds and executes the filtered discovery scenario serially. Each temporary issuer invokes the runner for its exact resolved HTTPS address. Ordinary test runs leave the optional plan disabled.

```sh
python3 scripts/config_op.py
```

The runner creates one private `oidcc-config-certification-test-plan` instance per store and executes its single `oidcc-discovery-endpoint-verification` module with discovery and static client registration. It requires matching identities, release, configuration and variant, a finished passing result and condition evidence without warnings, failures or review flags. It never creates a publication or certification package. A timeout or missing provider receipt fails the run. Inspect the restricted suite logs before any new run. The normal CI assurance job runs only synthetic controls for the runner.

## Evidence and release boundary

Retain the private JSON receipt, product commit, actual .NET and OpenIddict versions, container and TLS deployment manifest, exact plan configuration and protected unmodified suite exports. Review all conditions, including informational skips, against applicable requirements. A skipped requirement remains open. Avoid putting reports, credentials or logs in source control or public CI artifacts. Destroy disposable data after the approved evidence transfer. M09-D still requires the actual declared release configuration, both provider variants, supported Basic OP compatibility, independent review and the separate external approval process.
