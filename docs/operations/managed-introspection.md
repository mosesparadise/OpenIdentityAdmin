# Check managed API access online

An external API can use the managed issuer’s HTTPS introspection endpoint to check a presented access token against current issuer state. A positive response covers only the registered API and its granted API scopes. The API must still enforce the required scope and the caller’s authority for each operation. Local signature validation alone cannot see immediate revocation.

## Register the API

1. Upgrade the issuer and Migrator together. No new schema is needed. Use an enabled catalogue audience. Record its ID and exact resource string. That string becomes the dedicated client ID and must fit the client identifier limit of 100 characters. Reserved IDs and IDs already used by an application are unavailable. A longer resource cannot opt in.
2. Use a deployment operator account with the existing one-shot Migrator configuration for `Database:Provider` and the Platform and Sessions connections. Supply sensitive values through the deployment secret mechanism. Never pass a secret as a command argument or record the input.
3. Generate 32 random bytes in a secret manager and encode as canonical standard Base64. Pipe a single UTF-8 JSON document of at most 4,096 bytes from the secret source to the following command. Close the input stream after the document.

```sh
dotnet IdentityPlatform.Migrator.dll --Operation register-introspection-client
```

| Required JSON field | Value |
| --- | --- |
| `resource` | Exact catalogue resource string, for example `orders-api` |
| `audienceId` | Existing immutable catalogue ID for that resource |
| `expectedRevision` | Integer 0 to create or current registration revision to replace |
| `expiresAt` | Future Unix time in seconds, or 0 to disable an existing registration |
| `secret` | Newly generated Base64 credential, including for disablement |
| `operatorReference` | 1–64 ASCII letters, digits, dots, hyphens or underscores |
| `operationId` | Fresh nonempty GUID for the security audit |

Success returns exit code 0 after the registration and audit commit. The first revision is 1. Record the revision and operation ID in the deployment record. Each successful replacement increments the revision and invalidates the old secret. On failure or lost output reconcile the operation ID against the restricted security audit before issuing another command. Never retry automatically. The audit event is `introspection-registration`, with the audience ID, operator reference and outcome.

Pausing the audience blocks requests. Rotate or disable the credential while paused before resuming after a suspected leak. Disablement retains the dedicated identity and prevents deletion of the referenced audience. A fresh versioned replacement with future expiry can restore service. No application administrator can adopt this credential by creating or editing a managed client.

## Query the issuer

Discover `introspection_endpoint` from the configured trusted issuer. Send an HTTPS POST to `/connect/introspect` with `application/x-www-form-urlencoded` and HTTP Basic client authentication. Form-encode the client ID and secret individually before building the Basic credential. Send the access token in the single `token` field. Optional `token_type_hint` is advisory. Omit browser Origin, query parameters, other credentials, duplicate fields and redirects. Use a known content length, at most 16,384 bytes with a token of at most 8,192 characters. Keep the API credential, authorization header, tokens and response bodies out of logs and browser code.

| Result | API action |
| --- | --- |
| HTTP 200 with `active` true | Require the expected `aud`, unexpired `exp` and required API scope in `scope`. Use `client_id` for the presenting application and `sub` for the subject. No identity scopes or profile claims are disclosed. |
| HTTP 200 with only `active` false | Deny access. The token may be unknown, expired, revoked, for a different API, outside current authority or of another type. |
| HTTP 401 | Check the dedicated credential, registration and audience status. |
| HTTP 400 or other transport failure | Deny access and check the request format or issuer health. Never substitute an earlier positive result. |

Results are point-in-time decisions. Do not cache them. Native token status, presenter's live registration and scope assignments, catalogue identities and applicable user, grant and offline-family checks must all pass. Only a single matching audience is supported. A refresh token cannot be introspected or consumed here. API-only access after offline scope narrowing can remain active while UserInfo is denied.

Machine access tokens issued before this upgrade lack the registration revision and return inactive. Obtain a fresh token after rollout and after any machine registration revision change, including rotation and changes to assignments. Reassigning the same scope cannot revive the previous token. Offline JWT validation at another API remains subject to its own expiry and skew window.
