# Sign out a managed web session

## Registration

In Applications, choose a confidential web application using a shared secret, with or without required PAR. At creation, set **Sign-out return URL** to a dedicated HTTPS destination such as `https://app.example/signed-out`. Use the exact canonical URL without query, credentials, whitespace or fragment. The v1 creation field is `postLogoutRedirectUri`. Omission leaves managed logout disabled. The registered URL appears in details. Ordinary edits preserve it and cannot reuse it for sign-in. A clone needs its own security review and omits logout. Existing, keyed, public, machine and device registrations gain no new permission.

## Integration

1. Discover `end_session_endpoint` from the configured issuer's OpenID metadata. Use the original browser during the live managed sign-in window. It lasts at most five minutes from the initial request and can end sooner when a credential or ID token expires.
2. Keep the callback state server-side with a fresh, unpredictable, single-use value. End the application's own local session using its CSRF-protected sign-out control. Keep only the pending return correlation and the values needed to initiate sign-out.
3. Prefer top-level form POST from the registered return origin to the discovered endpoint. Send exactly one of each field below. Use a server-rendered, no-store page without third-party scripts, analytics or logging of form contents. Never put ID tokens in React state, browser storage or diagnostics. For clients using the standard GET request, the ID token can enter browser history, proxy logs or address sharing. Suppress query logging and prefer POST.

| Field | Value |
| --- | --- |
| `client_id` | Exact registered application identifier |
| `id_token_hint` | Original, current issuer ID token for this sign-in |
| `post_logout_redirect_uri` | Exact registered sign-out return URL |
| `state` | Opaque correlation value of up to 512 characters |

4. The issuer shows the application identifier and destination. A cross-site POST can reach review before the browser sends its SameSite=Lax cookie. Only the original browser can confirm with a protected, same-origin form and valid antiforgery proof. Cancel stays on the issuer. A missing or expired browser binding requires fresh sign-in.
5. Accept a return only at the exact registered destination with one matching state value. Consume the correlation once. A local rejection, missing return, timeout or lost response gives no proof of completion. Avoid automatic retries. Check the audit event before diagnosing an uncertain result.

## Scope and troubleshooting

The issuer removes this login's browser binding, retaining consumed code history. The `managed-session-ended` audit identifies the account and application. Session-bound UserInfo and online introspection reject the ended login. Other browser sessions, fixed administrator sessions, remembered consent and separately authorized offline access remain independent. Use [token revocation](managed-revocation.md) or the grant controls when those credentials must also end. A resource server validating tokens offline can continue accepting them until expiry plus its configured skew.

Check the current registration, exact URL, browser cookies and token lifetime first. Do not collect hints, callback state, antiforgery proofs, session handles or raw query strings in support evidence. This profile covers issuer-assisted logout in the internal managed host. Global session propagation, production activation and certification are separate.
