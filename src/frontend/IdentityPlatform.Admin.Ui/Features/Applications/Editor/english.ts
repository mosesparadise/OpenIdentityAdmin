import type { EditorState } from "./controller";
import type { Draft, Errors, RegistrationType } from "./input";
import type { SessionState } from "../../Session/observation";

export const entry = {
  backToApplications: "Back to applications",
  actions: "Application actions",
  create: "Create application",
  help: {
    loading: "Checking your session before you can create an application.",
    anonymous: "Sign in to create an application.",
    authenticated: "Your current permissions are checked when you submit.",
    elapsed: "Check your session again before creating an application.",
    unavailable: "Unable to verify your session. Check your connection and try again."
  } satisfies Record<SessionState["kind"], string>
};

const publicKeyHelp = "Copy the public parameters from the application’s RSA key. Keep the private key in the application’s server-side key store.";

export const registration = {
  type: "Application type",
  cancel: "Cancel",
  save: "Save the secret immediately after creation",
  once: "The generated secret is shown once. Hiding it, switching tabs, leaving this page or session expiry removes it from this view. It cannot be retrieved later. You can explicitly replace a lost secret from application details."
};

export const profiles = {
  web: {
    name: "Confidential web application",
    help: "Use this for a web application that handles sign-in on a server and can protect a client secret."
  },
  "par-web": {
    name: "Confidential web application with required PAR",
    help: "Every sign-in must start with an authenticated push to /connect/par using HTTP Basic and PKCE S256. Direct authorization requests are blocked. Clones keep this requirement."
  },
  "keyed-web": {
    name: "Confidential web application with a public key",
    help: publicKeyHelp
  },
  machine: {
    name: "Machine client",
    help: "Use this for a service that authenticates with a secret without an interactive user."
  },
  "keyed-machine": {
    name: "Machine client with a public key",
    help: publicKeyHelp
  },
  browser: {
    name: "Public browser application",
    help: "The browser exchanges its code with PKCE S256. Register each origin that will call the token or UserInfo endpoint."
  },
  native: {
    name: "Public native application",
    help: "Register an HTTPS callback that your operating system associates with the installed app. The app uses PKCE S256 without a client secret."
  },
  device: {
    name: "Public device application",
    help: "The device displays a code. Users enter it on the issuer’s verification page to sign in and approve access."
  }
} satisfies Record<RegistrationType, { name: string; help: string }>;

export const resetText = {
  callbacks: "HTTPS callbacks",
  signOut: "sign-out return URL",
  expiry: "credential expiry",
  origins: "browser origins",
  publicKey: "public key details",
  describe: (fields: string[]) =>
    `Changing the application type cleared ${new Intl.ListFormat("en").format(fields)}.`
};

export const labels = {
  postLogoutRedirectUri: "Sign-out return URL",
  kid: "Public key ID",
  modulus: "RSA public modulus",
  exponent: "RSA public exponent",
  origins: "Allowed browser origins",
  reason: "Reason",
  confirmed: "Confirm replacement",
  clientId: "Client ID",
  displayName: "Display name",
  redirectUris: "HTTPS callbacks",
  credentialExpiresAt: "Secret expiry (UTC)"
} satisfies Record<keyof Errors, string>;

export const fields = {
  check: "Check these fields",
  clone: "Confirm cloning",
  keyExpiry: "Key expiry (UTC)",
  optional: "(optional)",
  required: "(required)",
  serviceName: "The name shown in the service registration.",
  examples: {
    redirectUris: "https://app.example/callback",
    origins: "https://portal.example",
    credentialExpiresAt: "2030-12-31T23:59:59Z"
  },
  help: {
    clientId: "A unique, permanent identifier. Case-sensitive; no spaces. It cannot be renamed.",
    redirectUris: "One exact HTTPS URL per line, up to 10. No spaces, credentials or fragments. Values are not trimmed or changed.",
    origins: "One HTTPS origin per line, up to 10. Include any non-default port. Omit the path and trailing slash.",
    postLogoutRedirectUri: "Enable issuer sign-out with a separate HTTPS URL without a query or fragment. Set this only at creation. Clones omit it.",
    credentialExpiresAt: "Choose a future time in UTC: YYYY-MM-DDTHH:mm:ssZ. There is no default expiry or local-time conversion.",
    displayName: "The application name shown during sign-in and consent.",
    kid: "Use the key identifier from the public JWK.",
    modulus: "Copy the public JWK n value. Use an RSA key of at least 3072 bits.",
    exponent: "Copy the public JWK e value, commonly AQAB."
  } satisfies Record<keyof Draft, string>
};

const creating = "Creating application…";
const changing = "Keep this page visible. This change is sent once. An interrupted response may leave an unknown outcome. It will not be retried automatically.";
const lookup = "If the response is lost, check the applications list for its client ID.";

export const pending = {
  read: { title: "Loading application details…", help: "Checking current access and reading sanitized metadata." },
  create: { title: creating, help: "Keep this page visible. Creation is sent once. An interrupted response may leave a created application without its one-time secret." },
  "create-key": { title: creating, help: "Registering the application’s public key. If the response is interrupted, look up the client ID in Applications." },
  "create-device": { title: creating, help: `Registering the device application. ${lookup}` },
  "create-browser": { title: creating, help: `Registering the browser application. ${lookup}` },
  "create-native": { title: creating, help: `Registering the public native application. ${lookup}` },
  edit: { title: "Saving changes…", help: changing },
  "replace-key": { title: "Replacing public key…", help: changing },
  replace: { title: "Replacing secret…", help: changing },
  retire: { title: "Retiring application…", help: changing },
  clone: { title: "Cloning application…", help: changing },
  disable: { title: "Disabling application…", help: changing },
  enable: { title: "Re-enabling application…", help: changing }
} satisfies Record<Extract<EditorState, { kind: "working" }>["operation"], { title: string; help: string }>;

export const stopWaiting = {
  label: "Stop waiting",
  read: "Choose Stop waiting to stop loading details.",
  change: "Choose Stop waiting to leave this screen. A change already sent may still take effect."
};

export const recovery = {
  keyCreated: "The application was created with a public key. Find its client ID in Applications to review the registration.",
  title: "Review application status",
  clone: "Check the applications list for the submitted client ID before another explicit clone. The source details do not report clone completion.",
  client: "Submitted client ID"
};

export const confirmation = {
  created: "Application created",
  details: "Application details",
  registered: "Application created. Review the registration details below."
};

export const disclosure = {
  title: "Save your client secret now",
  warning: "Store it in your application’s secret store. This is the only time it is shown. Switching tabs, hiding this page or session expiry clears this view.",
  label: "Client secret",
  copy: "Select and copy the value using your browser. Hiding it here is permanent. Copies you make elsewhere are not removed.",
  hide: "I’ve saved it — hide secret"
};

export const editing = {
  identity: "Client ID (cannot be changed)",
  save: "Save changes",
  updated: "Application updated",
  nameOnly: "Only the display name can be changed here.",
  native: "Use an exact HTTPS callback on a domain associated with your native application.",
  browser: "Editing callbacks leaves the allowed browser origins unchanged.",
  separate: "Keep the sign-in callbacks separate from the registered sign-out return URL.",
  stale: "This version is no longer current.",
  conflict: "The server reported a registration conflict.",
  compare: "Reload current details and compare them with your intended changes. Your draft will not be reapplied. Enter only the changes still needed.",
  uncertain: "Your changes may have been saved.",
  saved: "Your changes were saved. Reload details to read the current configuration.",
  reload: "Reload current details"
};

export const replacement = {
  secret: "Secret replaced",
  key: "Public key replaced",
  keySaved: "The public key was replaced. Use the replacement key for new assertions.",
  warning: "Replacement requires current credential permission and a recent MFA sign-in.",
  publicOnly: "Enter only the public JWK fields. Keep the private key on the application server.",
  keyImpact: "The current key will stop working immediately",
  secretImpact: "The current secret will stop working immediately",
  prepareKey: "Configure the application to sign fresh assertions with the replacement key.",
  prepareSecret: "Save the replacement secret when shown and update your application’s secret store. A lost secret cannot be retrieved. Pending sign-ins must start again.",
  confirmKey: "I confirm that the current key for",
  confirmSecret: "I confirm that the current secret for",
  immediate: "will stop working immediately.",
  keyConfirmation: "Confirm public key replacement",
  keyUnknown: "The public key may have changed.",
  secretUnknown: "The secret may have changed.",
  verify: "Review the current registration and audit history before deciding whether to replace the credential again."
};

export const cloning = {
  from: "Clone configuration from",
  separate: "The new application starts disabled and gets a new one-time secret. User grants, consent, sessions and history stay with the source.",
  logout: "The clone will omit the sign-out return URL and issuer sign-out permission.",
  par: "The clone will also require pushed authorization requests (PAR) for every sign-in.",
  callbacks: "These callbacks are read-only. The new application will use the exact URLs shown.",
  assignments: "Assigned scopes to copy",
  empty: "No additional scopes.",
  version: "Each scope must still be eligible when you clone this version of the application.",
  confirm: "I reviewed this configuration and want a separate disabled application with a new credential.",
  warning: "Save the new secret immediately. Hiding the page clears it. If you lose it, you will need to replace it.",
  success: "Application cloned",
  next: "The clone is disabled. Save its new secret, then enable the application when ready. No credentials, user grants or consent were copied.",
  cleared: "The application was cloned. Its one-time secret has been removed from this view. You can replace it from the new application’s details.",
  uncertain: "The application may already have been cloned.",
  unsent: "No clone request was sent by this operation."
} as const;

export const statusChange = {
  application: "Application",
  reason: "Reason",
  maintenance: "Maintenance",
  security: "Security",
  configuration: "Configuration",
  review: "Review the reason and confirmation before continuing.",
  confirm: "Confirmation",
  disable: "I confirm that this application should be disabled.",
  enable: "I confirm that this application should be re-enabled.",
  permission: "This action requires current application lifecycle permission and a recent MFA sign-in.",
  denied: "Changing application status requires current lifecycle permission and a recent MFA sign-in. Sign in again or contact your administrator.",
  stop: "New sign-ins and token issuance will stop. Existing grants are not revoked. Sessions in other applications and already issued tokens validated offline may continue.",
  stopMachine: "New token issuance will stop. Existing grants are not revoked. Tokens validated offline may remain valid until expiry.",
  start: "New sign-ins can start again. Old sign-in attempts remain invalid.",
  startMachine: "The service can request tokens again with a valid credential.",
  secret: "Re-enabling does not extend the secret’s expiry.",
  key: "Re-enabling does not extend the public key’s expiry.",
  expires: "Expired credentials cannot authenticate. Current expiry",
  disabled: "Application disabled. Existing grants are not revoked.",
  enabled: "Application re-enabled.",
  uncertain: "The application status may have changed.",
  verify: "Reload current details and check the status before making another change.",
  unsent: "No lifecycle request was sent by this operation."
} as const;

export const retirement = {
  effect: "Retirement is permanent. New sign-ins and token issuance will stop, and grant revocation will be queued. The client ID stays reserved and history is retained. You cannot re-enable, edit or clone this application. Tokens validated offline may remain valid until expiry, and sessions in other applications may continue.",
  permission: "This action requires both application lifecycle and grant-revocation permissions, plus a recent MFA sign-in. Any incomplete grant job must be resolved first.",
  confirm: "I confirm that this application should be permanently retired with history retained.",
  destination: "The application moves from the normal list to Retired applications, where you can check revocation progress.",
  heading: "Application permanently retired",
  accepted: "Grant revocation was accepted. Check the recorded job for progress.",
  saved: "The application was permanently retired. Its client ID stays reserved and history is retained.",
  uncertain: "The application may already be permanently retired and revocation accepted.",
  verify: "Reload current details to check retirement and revocation progress before taking further action.",
  unsent: "No retirement request was sent by this operation.",
  denied: "Retirement requires both lifecycle and grant-revocation permissions and a recent MFA sign-in.",
  expired: "The retirement view expired. Reload current details to check the application status.",
  review: "Reload current details. Check for an existing revocation job and resolve any incomplete work before confirming retirement.",
  navigation: "Retired applications",
  recover: "Find the retained details and original revocation job in",
  action: "Permanently retire application"
} as const;

export const editorFeedback = {
  expired: "Your session observation has ended. Sign in again to continue.",
  displayExpired: "This display has expired. Return to applications to read current details.",
  secretExpired: "This display has expired. Return to applications to read current details; a secret’s expiry does not end your session.",
  replaceKeyDenied: "Replacing a public key requires credential permission and recent MFA.",
  registerKeyDenied: "Registering a key requires application-write and credential permissions and recent MFA.",
  replaceDenied: "Secret replacement requires current credential permission and a recent MFA sign-in. Sign in again to refresh your authentication; contact your administrator if access remains restricted.",
  cloneDenied: "Cloning requires current application-write permission and a recent MFA sign-in. Sign in again or contact your administrator.",
  denied: "Your current permissions do not allow this operation.",
  missing: "This registration could not be found.",
  invalid: "The server could not accept this request.",
  cleared: "The editor was cleared when you left or hid this view.",
  unknown: "We couldn’t confirm the requested operation.",
  possibleCreation: "The application may have been created.",
  checkDetails: "Reload current details before explicitly making another change.",
  checkList: "Check the applications list and details before attempting another create.",
  unavailableSecret: "An undisplayed secret cannot be recovered. You can explicitly replace it from current details.",
  created: "The application was created, but its one-time secret has been removed from this view. Details cannot retrieve it; you can explicitly replace it from current details.",
  replaced: "The secret was replaced, but its one-time secret has been removed from this view. Details cannot retrieve it; you can explicitly replace it from current details.",
  editUnsent: "No edit request was sent by this operation.",
  keyUnsent: "No key replacement request was sent by this operation.",
  secretUnsent: "No secret replacement request was sent by this operation.",
  createUnsent: "No creation request was sent by this operation."
} as const;

export const editorOutcome = {
  device: "The device application was created. Reload its details for integration settings.",
  browser: "The browser application was created. Reload details to read its callbacks and allowed origins.",
  native: "The native application was created. Reload details to read its registered callbacks.",
  signIn: "Sign in"
} as const;
