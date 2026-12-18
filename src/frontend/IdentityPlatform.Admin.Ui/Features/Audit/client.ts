import createClient from "openapi-fetch";
import type { paths, components, operations } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { bounded } from "../Applications/Editor/client";
import { utc } from "../Applications/Editor/input";
import { object } from "../Collection/observation";

export type Page = components["schemas"]["AuditPage"];
export const reportSize = 100;
export type Query = NonNullable<operations["ListBrowserAuditEvents"]["parameters"]["query"]>;
declare const AUDIT_ACTIONS: NonNullable<Query["action"]>[];
declare const AUDIT_OUTCOMES: NonNullable<Query["outcome"]>[];
export type Journal = Query["journal"];
const browser = AUDIT_ACTIONS.filter(value => value.startsWith("Browser"));
const ticket = AUDIT_ACTIONS.filter(value => value.startsWith("Ticket"));
const platform = AUDIT_ACTIONS.filter(value => !browser.includes(value) && !ticket.includes(value));
export function choices(journal: Journal) {
  return { actions: journal === "browser" ? browser : journal === "ticket" ? ticket : platform,
    outcomes: AUDIT_OUTCOMES.filter(value => (value === "Committed") === !!journal) };
}

const guid = /^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/u;
export function identifier(value: string) {
  return guid.test(value) && value !== "00000000-0000-0000-0000-000000000000";
}
const reference = (value: unknown) => typeof value === "string" && /^[0-9A-F]{64}$/u.test(value);
const actors = ["User", "account", "application", "machine"];
const targets = ["User", "Role", "Application", "application", "Scope", "Audience", "administrator-account", "pilot-account", "SubjectGrantJob"];
const otherActors = ["anonymous", "Visitor", "protocol-client", "local-operator", "withheld"];
const otherTargets = ["Registration", "authorization", "administrator-browser-login", "local-session-digest", "withheld"];
function identity(type: string, id: string | null, identified: string[], anonymous: string[]) {
  return identified.includes(type) ? id === null || (typeof id === "string" && identifier(id)) : anonymous.includes(type) && id === null;
}

function event(row: Page["items"][number], journal: Journal) {
  const { actions, outcomes } = choices(journal);
  const action = actions.some(value => value === row.action);
  const outcome = outcomes.some(value => value === row.outcome);
  if (journal) return action && outcome && row.actorType === "unattributed" && row.actorId === null && row.targetId === null &&
    (journal === "browser" ? row.targetType === "browser-session" : row.targetType === "session-ticket" && row.relatedCorrelation === null);
  return (row.action === "withheld" || action) && (row.outcome === "withheld" || outcome) &&
    identity(row.actorType, row.actorId, actors, otherActors) && identity(row.targetType, row.targetId, targets, otherTargets);
}

function valid(page: Page, query: Query, now: number) {
  if (!object(page, ["items", "pageSize", "nextCursor", "expiresAt", "from", "until"])) return false;
  const start = utc(page.from), end = utc(page.until), size = query.pageSize ?? 25;
  let previous = end, fraction = "";
  return start >= 0 && start < end && start % 1000 === 0 && end % 1000 === 0 &&
    end - start <= (query.from ? 31 : 7) * 86400000 &&
    (!query.from || start === utc(query.from)) && (!query.until || end === utc(query.until)) &&
    utc(page.expiresAt) > now && utc(page.expiresAt) <= now + 300000 && (size === 25 || size === reportSize) && page.pageSize === size &&
    Array.isArray(page.items) && page.items.length <= page.pageSize &&
    (page.nextCursor === null || (page.items.length === page.pageSize && typeof page.nextCursor === "string" &&
      page.nextCursor !== query.cursor && /^\d{1,12}\.\d{1,12}\.\d{1,19}\.[0-9a-f]{32}\.[0-9A-F]{64}$/u.test(page.nextCursor))) &&
    page.items.every(row => {
      if (!object(row, ["occurredAt", "action", "outcome", "actorType", "actorId", "targetType", "targetId", "correlation", "relatedCorrelation"])) return false;
      const instant = utc(row.occurredAt);
      if (!((query.journal || instant % 1000 === 0) && instant >= start && instant < end && instant <= previous)) return false;
      const digits = (row.occurredAt.match(/\.(\d+)/u)?.[1] ?? "").padEnd(7, "0");
      if (instant === previous && digits > fraction) return false;
      previous = instant;
      fraction = digits;
      return event(row, query.journal) &&
        (!query.actor || row.actorId === query.actor) && (!query.target || row.targetId === query.target) &&
        (!query.action || row.action === query.action) && (!query.outcome || row.outcome === query.outcome) &&
        reference(row.correlation) && (row.relatedCorrelation === null || reference(row.relatedCorrelation));
    });
}

export const signIn = "Sign in again to view audit history.";
/** Read one authorized page without browser persistence or upstream error text. */
export async function read(query: Query, signal: AbortSignal): Promise<Page | string> {
  const client = createClient<paths>({ baseUrl: window.location.origin, fetch: bounded });
  const { response, data } = await client.GET("/bff/api/v1/audit-events", {
    credentials: "same-origin", cache: "no-store", redirect: "error", params: { query },
    signal: AbortSignal.any([signal, AbortSignal.timeout(10000)])
  });
  if (response.status === 403) return "You do not have permission to view audit history.";
  if (response.status === 401) return signIn;
  if (response.status === 400) return query.journal ? "Enter both UTC dates in order, up to 31 days apart." :
    "Use full object IDs and enter both UTC dates in order, up to 31 days apart.";
  return response.status === 200 && data && valid(data, query, Date.now()) ? data : "Audit history is unavailable.";
}
