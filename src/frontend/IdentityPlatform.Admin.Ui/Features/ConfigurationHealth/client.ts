import createClient from "openapi-fetch";
import type { paths, components, operations } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { bounded } from "../Applications/Editor/client";
import { utc } from "../Applications/Editor/input";
import { identifier } from "../Audit/client";
import { object } from "../Collection/observation";

export type Page = components["schemas"]["DashboardPage"];
export type Item = components["schemas"]["DashboardItem"];
export type Issue = components["schemas"]["DashboardIssue"];
export type Query = NonNullable<operations["ListBrowserConfigurationHealth"]["parameters"]["query"]>;
export const reasons: Record<Issue["reason"], string> = {
  UnsafeRedirect: "Unsafe redirect", MissingPkce: "Missing PKCE", InvalidScopeReference: "Invalid scope reference",
  ExpiredCredential: "Expired credential", ExcessiveTokenLifetime: "Excessive token lifetime", InvalidTokenLifetime: "Invalid token lifetime"
};
export const empty = "00000000-0000-0000-0000-000000000000";
export const unavailable = "Configuration health is unavailable. Refresh to try again.";
const instant = (value: number) => Number.isSafeInteger(value) && value >= 0 && value <= 253402300799;
const optional = (value: number | null) => value === null || instant(value);

function history(issue: Issue) {
  return object(issue, ["reason", "version", "firstSeenAt", "openedAt", "lastSeenAt", "resolvedAt", "occurrences"]) &&
    issue.version === 1 && typeof issue.reason === "string" && Object.hasOwn(reasons, issue.reason) &&
    instant(issue.firstSeenAt) && instant(issue.openedAt) && instant(issue.lastSeenAt) && optional(issue.resolvedAt) &&
    issue.firstSeenAt <= issue.openedAt && issue.openedAt <= issue.lastSeenAt &&
    (issue.resolvedAt === null || issue.resolvedAt >= issue.lastSeenAt) && Number.isSafeInteger(issue.occurrences) && issue.occurrences > 0;
}

function valid(item: Item) {
  return object(item, ["applicationId", "retired", "revision", "completedAt", "dueAt", "leaseUntil", "attempts", "issues"]) &&
    typeof item.applicationId === "string" && identifier(item.applicationId) && typeof item.retired === "boolean" &&
    typeof item.revision === "string" && (item.revision === empty || identifier(item.revision)) &&
    optional(item.completedAt) && optional(item.dueAt) && optional(item.leaseUntil) &&
    Number.isInteger(item.attempts) && item.attempts >= 0 && item.attempts <= 3 &&
    (item.attempts > 0) === (item.leaseUntil !== null) && (item.revision === empty) === (item.dueAt === null) &&
    Array.isArray(item.issues) && item.issues.length <= 5 && item.issues.every(history);
}

export function observed(page: Page, query: Query, now: number) {
  if (!object(page, ["observedAt", "nextCursor", "expiresAt", "items", "canEvaluate", "canReadApplications", "canReadAudit"]) ||
    ![page.canEvaluate, page.canReadApplications, page.canReadAudit].every(value => typeof value === "boolean") ||
    !instant(page.observedAt) || !(utc(page.expiresAt) > now && utc(page.expiresAt) <= now + 300000) ||
    !Array.isArray(page.items) || page.items.length > 10) return false;
  let previous = query.cursor?.split(".")[0] ?? "";
  for (const item of page.items) {
    if (!valid(item) || previous >= item.applicationId || (query.application && query.application !== item.applicationId)) return false;
    previous = item.applicationId;
  }
  return page.nextCursor === null || (page.items.length === 10 &&
    page.nextCursor === [previous, query.state, query.rule].join("."));
}

export async function read(query: Query, signal: AbortSignal): Promise<Page | string> {
  const client = createClient<paths>({ baseUrl: window.location.origin, fetch: bounded });
  const { response, data } = await client.GET("/bff/api/v1/configuration-health", {
    credentials: "same-origin", cache: "no-store", redirect: "error", params: { query },
    signal: AbortSignal.any([signal, AbortSignal.timeout(10000)])
  });
  if (response.status === 401) return "Sign in again to check configuration health.";
  if (response.status === 403) return "You do not have permission to view configuration health.";
  return response.status === 200 && data && observed(data, query, Date.now()) ? data : unavailable;
}
