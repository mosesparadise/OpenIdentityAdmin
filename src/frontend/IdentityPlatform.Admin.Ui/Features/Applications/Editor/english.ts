import type { RegistrationType } from "./input";
import type { SessionState } from "../../Session/observation";

export const entry = {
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
