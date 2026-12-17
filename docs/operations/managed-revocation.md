# Revoke a managed application token

Use the issuer's discovery document to find `revocation_endpoint`. A managed issuer exposes `POST /connect/revoke` over HTTPS. Send a form with `Content-Type: application/x-www-form-urlencoded` and a known positive content length up to 16,384 bytes. Include exactly one `token` field of up to 8,192 characters. An optional `token_type_hint` of up to 128 characters is advisory. Omit query strings, duplicate fields, cookies, content encodings and redirects. Keep credentials and request bodies out of logs, browser storage and diagnostic evidence.

## Identify the application that obtained the token

Use one method from the live registration. Revocation has a dedicated managed-client check. Existing eligible registrations need no changes.

| Client | Request |
| --- | --- |
| Confidential web or machine with a secret | Send HTTP Basic with the separately form-encoded client ID and current secret. Omit client fields in the body. |
| Confidential web or machine with a signing key | Send `client_id`, a fresh `client_assertion` signed with the current approved RS256 key and `client_assertion_type=urn:ietf:params:oauth:client-assertion-type:jwt-bearer`. Use the same proof rules as the token endpoint, including the exact issuer as audience. A proof can be used only once across both endpoints. |
| Public native or device | Include `client_id`. Possession of the token and exact presenter binding are required. No shared secret is issued. |
| Public browser application | Include `client_id`. Use a simple form POST from the exact registered Origin, with credentials omitted and no custom headers. A different registered application's origin cannot act for this client. |

Only enabled managed applications with current credentials qualify. An API's [introspection registration](managed-introspection.md), a resource audience and an administrator session do not authorize revocation. For a retired or disabled application, use the existing administrative grant controls. The administrator BFF and pilot are outside this profile. The management OpenAPI and browser administration contracts are unchanged.

## Choose the effect

- Submit an access token to revoke just that token. Its authorization, any refresh capability and independent access tokens remain intact.
- Submit the latest valid refresh token to end that offline approval, including all linked access and refresh credentials. Stop renewing before revocation. A spent refresh token submitted here cannot end a successor. If a renewal may already have won, withdraw the approval through account security or administrative controls.
- Neither operation ends the issuer login or independently maintained application sessions. The issuer checks live state for UserInfo and introspection. External APIs validating signatures locally may still accept a token through expiry plus their clock skew.

## Interpret the result

| Result | Meaning and action |
| --- | --- |
| HTTP 200 with an empty JSON object | Discard the submitted credential. Invalid, expired, unsupported, foreign and already revoked tokens produce the same response. This result does not prove ownership or the end of another authorization. |
| HTTP 400 or 401 | Check form framing, client binding and current authentication. Never reuse a signed proof. |
| HTTP 5xx or lost response | The outcome is uncertain. Stop using the credentials and reconcile through authorized access controls. Avoid automatic retries and obtain fresh approval if needed. |

A committed change records `managed-access-client-revoked` or `managed-offline-client-revoked` with the application's internal identity as actor. Family changes link to the original correlation ID. Repeated or invalid submissions do not create another success audit. Never use the absence of a response alone as evidence that the change rolled back.
