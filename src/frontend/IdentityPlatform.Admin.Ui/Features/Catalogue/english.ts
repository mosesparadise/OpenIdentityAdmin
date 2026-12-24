import type { Draft, Kind } from "./input";

export const labels: Record<keyof Draft, string> = {
  name: "Identifier", displayName: "Display name", owner: "Owner or team", enabled: "Enabled",
  kind: "Scope type", consentText: "Consent text", audienceId: "Audience", disclosure: "Identity claims"
};

export const entries = {
  scope: {
    title: "Manage scopes", signIn: "Sign in to manage scopes", create: "Create scope", edit: "Edit scope", saved: "Scope saved.",
    name: "Scope name", details: "Scope details", confirm: "Confirm scope deletion", approve: "I confirm deletion of this scope.",
    remove: "Delete scope", back: "Back to scopes", empty: "No scopes yet. Create a scope to get started.", noMatch: "No matching scopes."
  },
  audience: {
    title: "Manage audiences", signIn: "Sign in to manage audiences", create: "Create audience", edit: "Edit audience", saved: "Audience saved.",
    name: "Resource identifier", details: "Audience details", confirm: "Confirm audience deletion", approve: "I confirm deletion of this audience.",
    remove: "Delete audience", back: "Back to audiences", empty: "No audiences yet. Create an audience to get started.", noMatch: "No matching audiences."
  }
} as const satisfies Record<Kind, Record<string, string>>;

export const fields = {
  required: "(required)",
  review: "Check these fields",
  identifier: "The permanent, case-sensitive identifier. System identifiers are reserved.",
  api: "API access",
  identity: "Identity information",
  fixed: "The type cannot change after creation.",
  describe: "Describe clearly what the application may receive or access.",
  find: "Find an audience",
  search: "Search audiences",
  select: "Choose an audience",
  outside: "(selected outside these search results)",
  disabled: "(disabled)",
  loading: "Finding audiences…",
  unavailable: "Audience choices are unavailable. Check your access or try the search again.",
  empty: "No matching audiences. Try a different identifier prefix.",
  selected: "Selected resource",
  matches: "Matching audiences",
  more: "More audiences match. Narrow the search to find the one you need.",
  pending: "Search to apply the new prefix. Your selection stays unchanged.",
  none: "No additional claims",
  email: "Email and verification status, after consent",
  exclusions: "No username, administrator role or permission claims are included.",
  mfa: "Changes require a recent password and authenticator sign-in.",
  save: "Save changes",
  cancel: "Cancel"
} as const;

export const workspace = {
  access: "Your current permissions are checked when you open or change an entry.",
  signIn: "Sign in", again: "Sign in again",
  loading: "Loading catalogue…", working: "Submitting change…", review: "Review catalogue status",
  reading: "Checking current access and reading catalogue entries.",
  sending: "This change is sent once. Stopping the wait does not cancel a change already accepted by the server.",
  prefix: "Search by identifier prefix", search: "Search", clear: "Clear search",
  changed: "Search to apply your new prefix. Paging uses the last search.",
  applied: "Current prefix", all: "All identifiers", previous: "Previous page", next: "Next page", page: "Page",
  limit: "Narrow the search to see more entries.",
  view: "View", status: "Status", disabled: "Disabled", owner: "Owner", none: "None",
  email: "Consented email and verification status", references: "References",
  referenced: "In use. Deletion is unavailable.", unused: "No current or retained references found",
  target: "Entry to delete", confirm: "Confirm deletion",
  condition: "Deletion completes only if your original approval remains valid and the entry is still unused.",
  queued: "Deletion queued", complete: "Deletion completed", stopped: "Deletion was not performed",
  deleted: "The entry was deleted and the result was recorded.",
  accepted: "The request was accepted. Deletion has not completed yet. Status checks do not extend the original approval.",
  check: "Check deletion status", recover: "Check original deletion request",
  replay: "Checking the original request resends the same deletion confirmation and request key.",
  uncertain: "The change may have completed. It will not be retried automatically."
} as const;

export const problems = {
  forbidden: "This action requires current permission and, for changes, a recent password and authenticator sign-in. Sign in again or check your access.",
  expired: "Sign in again before continuing.",
  missing: "The entry or deletion job was not found.",
  conflict: "The entry is referenced or conflicts with current state. Reload it before trying a change.",
  stale: "The entry changed. Reload it before submitting.",
  invalid: "The request was not accepted. Review the entry and try again.",
  "display-expired": "This view expired. Reload to check current access.",
  cleared: "This view was cleared after hiding the page or reaching its observation deadline. Reload to check current access.",
  unavailable: "The result is unavailable."
} as const;

export const failures = {
  none: "", stale: "The entry changed. Reload it before deciding whether to delete it.",
  referenced: "The entry is now in use and was kept.", authority: "Your account or permission changed. The entry was kept.",
  expired: "The original approval expired. The entry was kept.", missing: "The entry was already absent."
} as const;
