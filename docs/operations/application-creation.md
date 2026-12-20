# Choose an application type

Open **Applications** in the administrator workspace and select **Create application**. Choose the type before entering settings. Changing it clears profile-specific data. The service checks the signed-in administrator's permissions again on submission.

Every type requires a permanent, unique client ID (1–100 characters, case-sensitive, no whitespace) and a display name (1–200 characters). Use a separate registration for each security boundary.

| Application type | Use when | Callbacks | Origins | Sign-out URL | Expiry | Credential |
| --- | --- | --- | --- | --- | --- | --- |
| Confidential web application | A server handles sign-in and can protect a secret | Required | — | Optional | Required | One-time secret |
| Confidential web application with required PAR | The server pushes each authorization request before redirecting the browser | Required | — | Optional | Required | One-time secret |
| Confidential web application with a public key | The web server keeps its private signing key | Required | — | — | Required | Public key |
| Machine client | A service authenticates without a user | — | — | — | Required | One-time secret |
| Machine client with a public key | A service signs with its own private key | — | — | — | Required | Public key |
| Public browser application | Browser code handles the return and exchanges the code | Required | Required | — | — | None |
| Public native application | The OS associates an HTTPS callback with an installed application | Required | — | — | — | None |
| Public device application | The device shows a code and the user approves on another screen | — | — | — | — | None |

A dash means the field is absent. Only the public key rows request RSA parameters. The request body must fit within 32 KiB.

## Prepare the settings

- Enter one to ten distinct, exact HTTPS callbacks, one per line, such as `https://app.example/callback`. Omit spaces, credentials and fragments. Use an associated DNS name for a native app.
- For a browser application, list one to ten distinct HTTPS origins, one per line. Include any non-default port and omit the path and trailing slash. For example, `https://portal.example` is an origin.
- For web profiles offering sign-out, use a separate HTTPS destination without a query or fragment. Set this at creation. A clone omits it.
- Where required, enter an explicit future UTC instant using `YYYY-MM-DDTHH:mm:ssZ`. The form does no timezone conversion.
- For a public key, supply a printable ASCII key ID of 1–128 characters and the unpadded base64url public modulus and exponent from an RSA JWK of at least 3072 bits. Keep the private key in the server's key store.
- For required pushed authorization requests (PAR), configure the client to use HTTP Basic at `/connect/par` and PKCE S256. A direct authorization request will fail.

If a secret is expected, have the approved secret store ready before submission. The value appears once. Leaving the page, hiding it, switching tabs or reaching the display deadline can remove it. A lost secret requires deliberate replacement. Never paste it into a support request, screenshot or test record.
