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
