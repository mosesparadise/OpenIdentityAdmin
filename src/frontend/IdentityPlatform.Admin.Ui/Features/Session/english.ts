import type { SessionState } from "./observation";

/** Every observable session state needs an explicit heading and explanation. */
export const messages = {
  loading: {
    title: "Checking your session…",
    description: "Confirming the status of this browser session."
  },
  authenticated: {
    title: "You’re signed in",
    description: "Your local session is active. You can review its details or sign out below."
  },
  anonymous: {
    title: "Not signed in",
    description: "Sign in with a registered passkey or your password and authenticator code to view your session."
  },
  unavailable: {
    title: "We couldn’t check your session",
    description: "Try checking again. Your previous session details are hidden until we can verify them."
  },
  elapsed: {
    title: "Your last checked session has expired",
    description: "Check your session or sign in again to continue."
  }
} satisfies Record<SessionState["kind"], { title: string; description: string }>;

export const actions = {
  account: "Account ID",
  until: "Session valid until",
  view: "View session",
  signOut: "Sign out",
  signIn: "Sign in",
  retry: "Check again",
  check: "Check session"
};
