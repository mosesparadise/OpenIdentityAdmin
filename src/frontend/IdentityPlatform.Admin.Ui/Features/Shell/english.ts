/** Route identity is independent of the displayed English label. */
export const pages = {
  "/": "Overview",
  "/retired-applications": "Retired applications",
  "/applications": "Applications",
  "/scopes": "Scopes",
  "/audiences": "Audiences",
  "/users": "Users",
  "/roles": "Roles",
  "/grants": "Access",
  "/configuration-health": "Configuration health",
  "/key-inventory": "Issuer keys",
  "/audit": "Audit history",
  "/session": "Your session"
} as const;

export const introductions: Partial<Record<keyof typeof pages, string>> = {
  "/scopes": "Define access scopes and their consent information.",
  "/audiences": "Manage the resources that API scopes can address.",
  "/retired-applications": "Review retained history and complete grant revocation for permanently retired applications.",
  "/applications": "Register applications and review their sign-in configuration.",
  "/session": "Review this browser’s session and choose when to sign out."
};

export const overview = {
  eyebrow: "Your identity workspace",
  welcome: "Welcome to OpenIdentityAdmin",
  signedIn: "Review your current session or choose a workspace from the navigation.",
  anonymous: "Sign in to view your account and session details.",
  methods: "Sign-in options",
  options: "Use a registered passkey or your password and authenticator code.",
  review: "Review your session",
  status: "Your session, at a glance",
  timing: "See the latest checked status and when your local session is due to end.",
  reminder: "Checking status does not extend your session.",
  detail: "Session checks are read-only",
  explanation: "Checking your session does not extend it. When it ends, sign in again. Signing out offers separate local and issuer options."
};

export const shell = {
  title: (page: string) => `${page} · OpenIdentityAdmin`,
  skip: "Skip to content",
  home: "OpenIdentityAdmin home",
  brand: "OpenIdentity",
  brandSuffix: "Admin",
  menu: "Navigation",
  workspace: "Workspace",
  documentation: "API documentation",
  scalar: "Scalar",
  swagger: "Swagger UI",
  environment: "Local development",
  notices: "OpenIdentityAdmin · Notices",
  retention: "Local development · Data is discarded when the run ends",
  appearance: "Appearance",
  themes: { system: "System", light: "Light", dark: "Dark" }
};

export const fallback = {
  instruction: "Enable JavaScript to view your session in the workspace.",
  login: "Sign in",
  logout: "Sign out"
} as const;
