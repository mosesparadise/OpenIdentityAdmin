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
- For required pushed authorization requests (PAR), configure the client to use HTTP Basic at `/connect/par` and PKCE S256. In **Client integration settings**, check that the guide shows the push step. Send only `client_id` and the returned `request_uri` to `/connect/authorize`. A direct authorization request will fail. See the [issuer instructions](administrator-accounts.md) for the exact request fields and lifetime.

If a secret is expected, have the approved secret store ready before submission. The value appears once. Leaving the page, hiding it, switching tabs or reaching the display deadline can remove it. A lost secret requires deliberate replacement. Never paste it into a support request, screenshot or test record.

## Recover an interrupted registration

**If the outcome is uncertain, check the original client ID before submitting again.** A request that left the browser can still succeed. **Stop waiting** ends the wait in this view. It cannot undo a server change.

| What you see | What to do |
| --- | --- |
| **Check these fields** | Follow the links to the invalid fields. Correct the entries, review the profile and submit once. |
| **No creation request was sent by this operation.** | Resolve the reported problem, such as an expired session. Reopen the form and submit once. This message only covers the latest attempt. |
| **The application may have been created**, a conflict, or no result after submission | Follow the lookup steps below. Treat a lost connection or closed tab the same way. |
| **Application created** | Verify the registration. If a one-time secret is visible, store it before navigating away. For public or public-key applications, confirmation appears with the details and there is no generated secret to save. |

### Check the original client ID

1. Sign in again if needed. Return to **Applications**. Enter the full case-sensitive value in **Client ID starts with** and choose **Search**. This is a prefix search. Compare the entire ID, including case, and use **Next** if needed.
2. For an exact match, open **View details**. Check the application type, status, callbacks or origins and credential dates where applicable. Confirm ownership with the application team. A conflict can refer to an older registration. Leave a mismatched or unfamiliar registration unchanged.
3. If there is no exact match, check **Retired applications**. Retirement preserves history and reserves the ID permanently. A retired application cannot be re-enabled.
4. If access is denied, results are unavailable or the outcome remains unclear, ask an authorized administrator to check the registration and audit history around the attempt time in UTC. An empty search while a write is still in progress is inconclusive. Wait until the original request is accounted for before starting another registration. Never use a second ID just to bypass a conflict.

### Recover a missed secret

Only the two shared-secret web profiles and the shared-secret machine profile issue a secret. If the value was saved, use the approved store. Application details cannot retrieve it. If the correct registration exists and its value was lost, arrange replacement with the application owner.

1. Prepare the application’s secret store and coordinate the change. **Replacement invalidates the current secret immediately.** Pending sign-ins must restart. A replacement requires current credential permission and a recent MFA sign-in.
2. Open the verified registration’s details and choose **Replace secret**. Enter a future UTC expiry, review the client ID, confirm the impact and submit once.
3. Save the new value securely. Choose **I’ve saved it — hide secret** and check that the field disappears. Update the application and verify its normal sign-in or service flow. If the replacement response is lost, check current details and audit history before coordinating another change.

Keep secrets, private keys, tokens, cookies and raw responses out of tickets and screenshots. If a credential may have been exposed, follow the incident process immediately.
