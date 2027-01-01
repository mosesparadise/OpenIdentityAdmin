# Connect a managed application

Open **Applications**, select the saved registration, and expand **Client integration settings**. Use the deployment’s issuer for discovery and the client ID shown in the editor. The registration determines the grant type and how the client authenticates at the token endpoint.

| Application and credential | Grant | Token endpoint authentication |
| --- | --- | --- |
| [Confidential web with a shared secret](#confidential-web-application-with-a-shared-secret) | Authorization code with S256 | `client_secret_basic` |
| [Confidential web with a signing key](#confidential-web-application-with-a-public-key) | Authorization code with S256 | `private_key_jwt` (RS256) |
| [Installed native app](#connect-an-installed-app) | Authorization code with S256 | `none` |
| [Public browser app](#public-browser-client) | Authorization code with S256 | `none` |
| [Machine with a shared secret](#confidential-machine-client) | Client credentials | `client_secret_basic` |
| [Machine with a signing key](#machine-client-with-a-public-authentication-key) | Client credentials | `private_key_jwt` (RS256) |
| [Public device](#register-and-verify-a-public-device) | Device authorization | `none` |

## Read the versioned management contracts

Start the disposable Development demo with `dotnet run --project src/aspire/IdentityPlatform.AppHost --launch-profile local-demo` and sign in to the administrator workspace. Open **Scalar** or **Swagger UI** from the workspace and use the document selector. You can also open `/docs/scalar/` or `/docs/swagger/index.html` directly on the same BFF origin. Both viewers are read-only. The demo guide covers local HTTPS setup and administrator enrollment. [Demo setup](../024-aspire-sample-client-api/quickstart.md)

| Document | Same-origin JSON | Use |
| --- | --- | --- |
| Browser BFF v1 | `/openapi/bff-v1.json` | Browser requests to `/bff/api/v1/…` use the administrator session cookie. The document describes anti-forgery requirements for writes. |
| Downstream Admin API v1 | `/openapi/v1.json` | Server-side clients call `/api/v1/…` at the displayed Admin API origin using a bearer token. The BFF supplies its stored credential when you read this document through the viewer. |

The operations and schemas shown depend on your current permissions. For example, registering a web or machine client with a public key requires both `applications.write` and `applications.credentials`. In Swagger, select an operation to read its parameters and responses. In Scalar, choose a tag in the sidebar, then select the method and path. Reload after your permissions change. Use **Applications** for registration and credential replacement.

## Confidential web application with a shared secret

1. Choose **Create application** and **Confidential web application**. Enter the client ID, display name, exact HTTPS callback and a future UTC expiry for the secret.
2. Save the one-time secret in the web server’s secret store before leaving the creation screen. If you lose it, use **Replace secret** and update the application’s secret store with the replacement.
3. Configure the server-side OIDC library with the saved client ID, one of the registered callbacks, response type `code`, scope `openid`, PKCE `S256` and token endpoint authentication method `client_secret_basic`. Load the secret on the server.
4. Start sign-in using fresh state, nonce and verifier values. After the user completes password, MFA and consent, verify state and exchange the code at the discovered token endpoint using the same callback, original verifier and client credentials. Validate the ID token against the issuer’s signing keys, the expected issuer, client ID and nonce.

To call the sample orders API, assign and request its `orders.read` scope. The Aspire walkthrough shows the complete callback, sample configuration and resource request. [Confidential web sample](../024-aspire-sample-client-api/quickstart.md)

## Connect an installed app

Use this profile for an installed app that receives sign-in callbacks at an HTTPS URL
on a domain you control. Configure the operating system’s association between that
domain and the app. Verify on a device that opening the callback URL launches the
intended app. The identity server checks the registered redirect URI. Device routing
is the app owner’s responsibility.

### Register the callback

1. In the administrator workspace, open **Applications**, choose **Create application**
   and select **Public native application**.
2. Enter a permanent client ID, a display name the user will recognize, and one exact
   HTTPS callback per line. Save the registration.
3. Open **Client integration settings** in the application details. Copy the client ID
   and one registered redirect URI to the installed app’s OIDC library. Use the
   deployment’s configured issuer for discovery.

For example, an app registered as `native-application-link` with callback
`https://mobile.example.test/callback` uses the following settings. Substitute the
values shown for your registration.

| OIDC setting | Example |
| --- | --- |
| Client ID | `native-application-link` |
| Redirect URI | `https://mobile.example.test/callback` |
| Response type | `code` |
| PKCE challenge method | `S256` |
| Token endpoint authentication method | `none` |
| Initial scope | `openid` |

### Sign in and verify the result

Start authorization in the system browser. Let the OIDC library generate fresh
state, nonce and PKCE verifier values for this sign-in. Keep the verifier in the app
until the callback arrives. The user signs in, completes MFA and approves consent.

On return, let the library validate the callback and exchange the code with the same
redirect URI, client ID and original verifier. Omit client secret and HTTP Basic
credentials. Have the library validate the ID token against the configured issuer,
client ID and nonce. Use the access token for UserInfo and match its returned
subject to the validated ID token subject.

To call an API, first have an administrator assign an enabled scope for that API to
the registration. Request the scope during a new sign-in. For example, requesting
`openid orders.read` after assigning `orders.read` for `orders-api` yields an access
token for that audience. An assigned `email` scope must also be requested and
consented to before UserInfo can return the available email.

The [two-provider journey](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/ManagedApplications/NativeClientJourneyTests.cs)
exercises registration, consent, exchange and UserInfo with synthetic accounts.

## Public browser client

In **Applications**, choose **Create application** and **Public browser application**.
Supply the exact HTTPS redirect URI used by the OIDC library. Enter each HTTPS origin
from which the application will fetch discovery, signing keys, tokens or UserInfo.
Origins contain the scheme, host and any non-default port. A callback such as
`https://signin.example/callback` and an origin such as `https://portal.example`
are separate inputs. Registering a callback grants no cross-origin access.

Configure the OIDC library with the deployment issuer, saved client ID and redirect
URI, response type `code`, scope `openid`, PKCE `S256` and token endpoint
authentication method `none`. The library should generate fresh state, nonce and
verifier values for each sign-in and verify them on return. Open the authorization
endpoint through top-level navigation. For cross-origin fetches, omit cookies.
Send the access token to the discovered UserInfo endpoint in the Authorization
bearer header. Disabling or retiring the registration withdraws its access.


## Confidential machine client

In Applications, choose **Machine client**. Register a service client ID, a display
name, and an explicit UTC secret expiry. Copy the one-time secret to the service’s
secret store. Assign at least one enabled API scope and configure the service with
the issuer address, client ID and secret. Each token request can target one API
audience. For example, assign `orders.read` for `orders-api`.

Use OAuth client credentials with HTTP Basic client authentication. Send a form
containing `grant_type=client_credentials&scope=orders.read` to the HTTPS token
endpoint advertised in issuer discovery. Use the returned `access_token` as the
bearer for `GET /orders`. The sample orders API validates the signature, issuer,
audience, lifetime and `orders.read` scope. The token represents the service and
contains `identity_type=machine`. The client receives its expiry in `expires_in`.

Replacement immediately stops the old secret from obtaining another token.
Disablement and permanent retirement also stop new exchanges. An API performing
offline validation can accept a previously issued token until its expiration.

Each successful machine exchange retains one native access-token row. Secret
and keyed machine registrations share [110,000 retained access slots](../082-issuer-capacity/bounds.md)
across all issuers. Expiry, revocation, disablement and retirement do not free
slots. At the limit new machine issuance stops. The other managed token pool
retains its 20,000-row ceiling. Reuse a token only for its authorized audience
and scopes within its advertised lifetime. No automatic reclamation is enabled.

## Register and verify a public device

In **Applications**, choose **Create application**, select **Public device application** and enter a permanent client ID and a display name users will recognize at consent. Open **Client integration settings** on the saved registration to see the device grant and client ID. Assign any additional scopes the device needs before asking users to approve them.

An API client acting for an administrator with fresh MFA and `applications.write` can send the same registration to `POST /api/v1/applications/device-registrations` with the following JSON.

```json
{"clientId":"meeting-room-display","displayName":"Meeting room display"}
```

The response is `201 Created` with application details and an `ETag`. Use the current version for subsequent edits. To rename a device, send the new `displayName` and an empty `redirectUris` array to `PUT /api/v1/applications/{id}` with `If-Match`. The device authenticates at the token endpoint with method `none`. Disabling the registration stops issuance. Permanent retirement also reserves its client ID and retains the revocation job and application history.

The managed issuer advertises its device authorization endpoint in discovery. A device with an enabled public device registration starts the flow by posting a URL-encoded form to `/connect/device` with its `client_id` and a space-separated `scope` that includes `openid`. It may request the email and API scopes assigned to that registration.

1. Display the returned `verification_uri` and `user_code`. Keep the separate `device_code` on the device.
2. The user opens the verification address, enters the displayed code, and signs in with their password and a fresh authenticator code. The consent page shows the registered application name, client ID, matching code and requested access. Approval and cancellation both finish on the issuer.
3. Post `client_id`, `device_code` and `grant_type=urn:ietf:params:oauth:grant-type:device_code` to `/connect/token`. Wait for the advertised interval before polling, or five seconds when the response omits it. Continue on `authorization_pending`. On `slow_down`, increase the interval by five seconds for all subsequent polls.
4. An approved device can redeem once within the original ten-minute lifetime. Stop on `access_denied`, `expired_token` or `invalid_grant`. To try again, request a new code pair. Use the access token as a bearer credential for the granted resource or the issuer’s UserInfo endpoint.

## Machine client with a public authentication key

In **Applications**, choose **Create application** and **Machine client with a
public key**. Enter the public JWK's key ID, modulus and exponent. Choose a UTC
expiry. The details page shows the service's `private_key_jwt` integration settings.
**Replace public key** accepts the new public parameters and requires explicit
confirmation. Publish the new key before switching the service to it.

Keep the private RSA signing key in the service's key store. To automate registration, submit its public
JWK at `POST /api/v1/applications/machine-key-registrations` using a current
administrator bearer with both `applications.write` and
`applications.credentials` and MFA completed within the preceding five minutes.

```json
{
  "application": {
    "clientId": "orders-indexer",
    "displayName": "Order indexing service",
    "credentialExpiresAt": "2030-01-01T00:00:00Z"
  },
  "publicKey": {
    "kty": "RSA",
    "kid": "orders-signing-key",
    "alg": "RS256",
    "use": "sig",
    "n": "<base64url public modulus>",
    "e": "AQAB"
  }
}
```

Choose a future expiry and use the actual public parameters from an RSA key of
at least 3072 bits. Assign the service an enabled API scope. Configure its OAuth
library for `client_credentials` with `private_key_jwt` at the discovered token
endpoint. Sign each assertion with RS256, the registered `kid`, and
`typ=client-authentication+jwt`. Set `iss` and `sub` to the exact client ID,
`aud` to the canonical discovery issuer, and `iat` and `exp` to integer Unix
seconds at most 60 seconds apart. Supply a fresh URL-safe `jti` of 16–128
characters. Send the form fields `grant_type`, `client_id`, `scope`,
`client_assertion_type=urn:ietf:params:oauth:client-assertion-type:jwt-bearer`,
and `client_assertion`. Use the resulting bearer token at the assigned API.

To rotate, retrieve the ETag from `GET /api/v1/applications/{id}`. POST to
`/api/v1/applications/{id}/key-replacements` with that value in `If-Match`,
a new `publicKey`, a future `credentialExpiresAt`, and `confirm` set to
`true`. Rotation requires current credential permission and fresh MFA. The
old key stops authenticating at commit. Use a fresh assertion identifier after
rotation. Previously issued access tokens may remain usable at offline APIs
until their expiry.

## Confidential web application with a public key

Choose **Confidential web application with a public key** in the application editor.
Enter the client ID, display name, exact HTTPS callback URLs, credential expiry and
public RSA signing JWK. For the administrator API, use
`POST /api/v1/applications/web-key-registrations` with the same public key envelope
as the machine example and a `redirectUris` array inside `application`. Assign
the API scopes the application needs. Keep the private key in the web application's
server-side key store.

Configure the OIDC library to use authorization code, PKCE S256 and
`private_key_jwt`. At authorization, use the registered client ID and callback,
a fresh state and nonce, and the S256 challenge. The issuer asks the user to sign
in, complete MFA and approve the requested scopes. After verifying state at the
callback, exchange the returned code at the discovered token endpoint from the
web application's server.

Send the seven form fields `grant_type=authorization_code`, `client_id`, `code`,
`redirect_uri`, `code_verifier`, `client_assertion_type` and `client_assertion`.
Use the original callback and verifier and a fresh RS256 assertion with the
issuer audience, lifetime, type and identifier described in the machine example.
Validate the returned ID token, nonce, issuer and audience through the OIDC library.
Use the access token at the resource for the granted scope. Rotate the public
key through the same versioned key-replacement endpoint.
