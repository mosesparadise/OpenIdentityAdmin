# Managed RP-initiated logout

[Approval](../../docs/approval.md) · [Logout and browser security](../../docs/approved-v0.2/03-protocol-security.md) · M07-C

A confidential web operator can explicitly register a separate HTTPS return during shared-secret creation. Existing callbacks grant no logout permission. An RP presents an issuer ID token, client, exact return and state to the discovered end-session endpoint. The original browser can review the client and destination before consenting. A protected issuer POST ends only this managed login and returns only state. No sign-out on navigation, invalid proof, expired sessions or replay. Keep fixed BFF, ordinary account and independent offline authority separate.

A form POST from the registered return origin may reach review before the browser sends its SameSite=Lax cookie. Confirmation requires both the original browser and a sealed review proof. The original browser proof is correlation only. Require native validation, the live consumed interaction and current native token, authorization, account and registration. Preserve audit atomicity and deny uncertain responses. No new authentication cookie, global logout, certification or release activation.
