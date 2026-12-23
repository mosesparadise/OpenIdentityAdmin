import type { Issue, Query } from "./client";

export const confirmation = {
  forApplication: "Check now for ",
  check: "Check now",
  heading: "Check this application?",
  description: "Run all five rules and update finding history. This records an audit event and leaves application settings unchanged.",
  cancel: "Cancel",
  confirm: "Confirm check",
  busy: "Checking configuration…"
} as const;

export const dashboard = {
  completed: "Check completed.",
  expired: "Results expired. Refresh to check access.",
  changed: "Apply filters to update the results.",
  retired: "Retired",
  unchecked: "Not checked",
  clean: "No open findings",
  single: "1 open finding",
  multiple: " open findings",
  applications: "Applications",
  findings: "Open findings",
  interruptions: "Interrupted",
  scope: "Counts cover this page. Retired applications count toward the application total only.",
  refreshHelp: "Refresh reads recorded results. Check now runs all five rules and updates finding history.",
  readOnly: "Your current access allows viewing results only.",
  historical: "Retired applications keep their history and cannot be checked again.",
  retrySignIn: "Sign in again",
  emptyHint: "Try a different application ID or clear the filters.",
  checking: "Checking session…",
  retry: "Retry session check",
  signIn: "Sign in to inspect applications",
  heading: "Application checks",
  refresh: "Refresh",
  loading: "Loading checks…",
  nav: "Health results",
  previous: "Previous page",
  page: "Page",
  next: "Next page",
  observed: "On this page ·",
  empty: "No applications found.",
  last: "Last checked",
  running: "Check in progress",
  interrupted: "Check interrupted",
  attempt: "· Attempt",
  due: "Due since",
  nextCheck: "Next eligible check",
  applicationFor: "View application ",
  application: "View application",
  auditFor: "View audit history for ",
  audit: "View audit history"
} as const;

export const inspection = {
  hint: "Use the application ID with hyphens, or leave this blank to include all applications.",
  invalid: "Enter a nonzero application ID with hyphens, or leave it blank.",
  archived: "Historical finding",
  id: "Application ID",
  all: "All applications",
  status: "Health status",
  statuses: "All statuses",
  rule: "Rule history",
  rules: "All rules",
  lifetime: "Token lifetime",
  apply: "Apply filters",
  clear: "Clear filters",
  history: "Finding history (",
  open: "Open",
  resolved: "Resolved",
  version: "Rule version",
  occurrences: "Occurrences",
  first: "First seen",
  opened: "Last opened",
  last: "Last seen"
} as const;

export const states: [NonNullable<Query["state"]>, string][] = [
  ["open", "Open findings"], ["resolved", "Resolved history"], ["unevaluated", "Not checked"],
  ["interrupted", "Interrupted"], ["running", "In progress"], ["clean", "No open findings"], ["retired", "Retired"]
];

export const guidance: Record<Issue["reason"], string> = {
  UnsafeRedirect: "Review the sign-in and sign-out redirect addresses.",
  MissingPkce: "Require proof key for code exchange for this client.",
  InvalidScopeReference: "Review assigned scopes and their availability.",
  ExpiredCredential: "Replace the expired credential through the approved application workflow.",
  ExcessiveTokenLifetime: "Review token lifetimes against the issuer limits.",
  InvalidTokenLifetime: "Check the format and duration of the configured token lifetimes."
};

export const reasons: Record<Issue["reason"], string> = {
  UnsafeRedirect: "Unsafe redirect", MissingPkce: "Missing PKCE", InvalidScopeReference: "Invalid scope reference",
  ExpiredCredential: "Expired credential", ExcessiveTokenLifetime: "Excessive token lifetime", InvalidTokenLifetime: "Invalid token lifetime"
};

export const clientText = {
  unavailable: "Configuration health is unavailable. Refresh to try again.",
  signIn: "Sign in again to check configuration health.",
  forbidden: "You do not have permission to view configuration health.",
} as const;

export const evaluationText = {
  uncertain: "The result is unknown. Refresh and review the last check before trying again.",
  denied: "This check requires evaluation access and recent multi-factor authentication.",
  expired: "Access expired. Sign in again to run a check.",
  proof: "Could not verify the request. Refresh before trying again.",
  missing: "This application is no longer available for checks.",
  busy: "An evaluation is in progress. Refresh after it finishes.",
  stale: "The observation changed. Refresh and review it before confirming again.",
} as const;
