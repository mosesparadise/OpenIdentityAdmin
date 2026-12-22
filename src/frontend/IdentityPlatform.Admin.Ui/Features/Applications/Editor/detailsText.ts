import type { RegistrationType } from "./input";

export const registrationLabels: Record<RegistrationType, string> = {
  web: "Managed confidential web application",
  "par-web": "Managed confidential web application with required PAR",
  "keyed-web": "Managed confidential web application with a public key",
  native: "Managed public native application",
  browser: "Managed public browser application",
  device: "Managed public device application",
  machine: "Managed machine client with a shared secret",
  "keyed-machine": "Managed machine client with a public key"
};

const machineFlow = "Client credentials for assigned API scopes.";
const webFlow = "Authorization code with PKCE S256 and a shared client secret. OpenID sign-in with assigned scopes.";
export const flow: Record<RegistrationType, string> = {
  web: webFlow,
  "par-web": webFlow + " Pushed authorization requests (PAR) are required.",
  "keyed-web": "Authorization code with PKCE S256 and signed client assertions. OpenID sign-in with assigned scopes.",
  browser: "Authorization code with PKCE S256 and registered browser origins. OpenID sign-in with assigned scopes.",
  native: "Authorization code with PKCE S256 and an OS-associated HTTPS callback. OpenID sign-in with assigned scopes.",
  device: "Device authorization with an issuer verification code and explicit consent.",
  machine: machineFlow,
  "keyed-machine": machineFlow
};

export const detail = {
  name: "Display name",
  unnamed: "Unnamed application",
  client: "Client ID",
  registration: "Registration",
  retiredRegistration: "Permanently retired managed application",
  readOnly: "Read-only registration",
  status: "Application status",
  retired: "Permanently retired",
  enabled: "Enabled",
  disabled: "Disabled",
  profile: "Sign-in profile",
  authentication: "User authentication",
  policy: "A fresh password and MFA are required. Explicit consent is the default. No administrator permissions are granted to this client.",
  signOut: "Sign-out return URL",
  callbacks: "HTTPS callbacks",
  hidden: "Not exposed for this read-only registration.",
  origins: "Allowed browser origins",
  registered: "Key registered (UTC)",
  issued: "Secret issued (UTC)",
  keyExpiry: "Key expires (UTC)",
  secretExpiry: "Secret expires (UTC)",
  expired: " — expired",
  retiredAt: "Retired at",
  retained: "History is retained and the client ID stays reserved. This application cannot be re-enabled. Tokens validated offline may remain valid until expiry, and sessions in other applications may continue.",
  history: "Check the recorded revocation job below. Retirement is permanent even if revocation stops.",
  immutable: "Client ID cannot be changed. Details never return a previously issued secret.",
  unmanaged: "System-owned and unmanaged registrations cannot be changed through this editor.",
  edit: "Edit application",
  replaceKey: "Replace public key",
  replaceSecret: "Replace secret",
  clone: "Clone application",
  disable: "Disable application",
  enable: "Re-enable application",
  retire: "Retire application"
};

export const integration = {
  title: "Client integration settings",
  disabled: "This application is disabled. Re-enable it before testing these settings.",
  device: "Use issuer discovery to find the device authorization and token endpoints. Display the verification URI and user code returned for the device.",
  poll: "Wait the advertised interval between token requests. On slow_down, add five seconds to the interval. Stop when the user refuses or the code expires.",
  machine: "Assign an API scope to this service. Send the assigned scope in the token request and request scopes for one API audience at a time.",
  placeholder: "<read from your server-side secret store>",
  discovery: (client: "browser" | "native" | "server-side") =>
    `Use your deployment’s issuer address for discovery. Configure the ${client} OIDC client with the following settings and choose one registered callback for each sign-in.`,
  pkce: "Generate a fresh PKCE verifier and challenge for each request. Request additional scopes only after assignment to this application.",
  push: "Before redirecting the browser, POST the authorization parameters to /connect/par from the server using HTTP Basic and PKCE S256. Omit client_id and credentials from the form body. Keep the verifier on the server.",
  redirect: "After a successful push, immediately open /connect/authorize with only client_id and the returned request_uri. Keep this reference private. Never replay a push.",
  origins: "Make cross-origin requests from one of the allowed browser origins shown above and omit cookies.",
  assertion: "Keep the private RSA key on the server. Use the registered key ID and a fresh assertion identifier (jti) for each token request."
};
