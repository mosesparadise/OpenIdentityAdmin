# Read a signed-in user's current claims

Use `userinfo_endpoint` from your trusted managed issuer's discovery document. It must identify the expected HTTPS issuer and `/connect/userinfo` path. The issuer-wide `claims_supported` list describes capabilities across token types. Each UserInfo response depends on the subject, current policy and granted scopes.

## Choose one bearer transport

| Method | Credential | Body |
| --- | --- | --- |
| GET | Authorization bearer header | Empty |
| POST | Authorization bearer header | Empty, with no Content-Type or with the form media type |
| POST | One `access_token` form field | UTF-8 `application/x-www-form-urlencoded` |

Prefer the header. For example, on an HTTPS connection to the configured issuer, a client can send the following request. The value in angle brackets stands for a freshly obtained access token.

```http
POST /connect/userinfo HTTP/1.1
Host: issuer.example.test
Authorization: Bearer <access token>
Content-Length: 0

```

Send only a human access token issued to the application with `openid` still granted. Omit query parameters, duplicate fields, additional credentials, redirects and content encodings. The token limit is 16,384 characters for the header and 8,192 for the form value. The form body limit is 16,384 bytes. Never log the token, request body or profile. Keep access tokens out of persistent browser storage.

For a registered public browser client use a credential-free fetch from the exact registered HTTPS origin. The browser can preflight GET or POST with Authorization and Content-Type. A successful preflight does not authorize a specific token. The actual request must match the token's presenting application and include no cookies. The administrator BFF continues to make no UserInfo request.

## Verify the result

On HTTP 200 require an exact match between `sub` and the subject of the validated ID token for this issuer and session. Discard the entire response if they differ. Treat the issuer and subject together as the identity. An email address can change and is unsuitable as an account key.

| Current authorization | Example JSON |
| --- | --- |
| OpenID only, a scope with disclosure disabled, or no current email | `{"sub":"sample-subject"}` |
| Explicitly consented email disclosure with an unconfirmed current address | `{"sub":"sample-subject","email":"current@example.test","email_verified":false}` |

Only the catalogue's identity disclosure rule can enable the pair. A custom identity scope with email disclosure can release it. A scope named `email.label` with disclosure disabled cannot. API audiences, names, descriptions and assigned account attributes grant no profile access. The issuer omits both fields when the address is absent. Username, roles, administrative permissions and arbitrary user claims are excluded.

UserInfo reads live account state. Changed consent, application policy, scope assignments, account eligibility or [revocation](managed-revocation.md) can invalidate a previously usable token. An offline renewal that drops `openid` can retain access to its approved API while losing UserInfo access. Use [introspection](managed-introspection.md) for the API's independent decision.

## Handle errors

Reject malformed requests and oversized input locally. HTTP 400 indicates invalid transport and the request guard can return 413 for an oversized body. HTTP 401 with a Bearer challenge requires a usable access token. Do not fall back to cached claims or a cookie on failure. A server or network failure gives no current profile decision. Follow the application's sign-in and renewal policy without automatic credential retries.
