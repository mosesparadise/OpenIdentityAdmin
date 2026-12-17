import createClient from "openapi-fetch";
import type { paths, components, operations } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { bounded } from "../Applications/Editor/client";
import { utc } from "../Applications/Editor/input";
import { object, validText } from "../Collection/observation";

export type Page = components["schemas"]["AccessPage"];
export type Query = NonNullable<operations["ListBrowserAuthorizations"]["parameters"]["query"]>;
export type Reason = components["schemas"]["RevokeAccess"]["reason"];
export const routes = {
  Authorizations: "/bff/api/v1/authorizations", "Token metadata": "/bff/api/v1/tokens", "Local sessions": "/bff/api/v1/sessions"
} as const;
export type View = keyof typeof routes;
const client = () => createClient<paths>({ baseUrl: window.location.origin, fetch: bounded });
const options = (signal: AbortSignal) => ({ credentials: "same-origin", cache: "no-store", redirect: "error",
  signal: AbortSignal.any([signal, AbortSignal.timeout(10000)]) } as const);
const guid = /^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/u;

function valid(page: Page, view: View, now: number) {
  return object(page, ["items", "pageSize", "nextCursor", "expiresAt"]) && page.pageSize === 25 &&
    utc(page.expiresAt) > now && utc(page.expiresAt) <= now + 300000 &&
    (page.nextCursor === null || typeof page.nextCursor === "string" && /^\d{1,19}\.\d{1,6}$/u.test(page.nextCursor)) &&
    Array.isArray(page.items) && page.items.length <= 25 && page.items.every(row =>
      object(row, ["authorizationId", "subject", "client", "kind", "status", "createdAt", "endsAt"]) &&
      (view === "Authorizations" ? typeof row.authorizationId === "string" && guid.test(row.authorizationId) : row.authorizationId === null) &&
      (row.subject === null || validText(row.subject, 450)) &&
      (view === "Local sessions" ? row.client === null : validText(row.client, 256)) &&
      validText(row.kind, 256) && validText(row.status, 256) && Number.isFinite(utc(row.createdAt)) &&
      (row.endsAt === null || Number.isFinite(utc(row.endsAt))));
}

/** Never retain a projection beyond either its live API or local browser deadline. */
export async function read(view: View, query: Query, signal: AbortSignal): Promise<Page | string> {
  const { response, data } = await client().GET(routes[view], { ...options(signal), params: { query } });
  if (response.status === 403) return "You do not have permission to view these records.";
  if (response.status === 401) return "Sign in again to view access.";
  if (response.status === 400) return "Check your filters. Use both UTC dates, up to 31 days apart.";
  return data && valid(data, view, Date.now()) ? data : "Access records are unavailable.";
}

/** Sends one confirmed command with a purpose-specific cookie proof. Ambiguous outcomes require a fresh read. */
export async function revoke(id: string, reason: Reason, deadline: number, signal: AbortSignal) {
  const api = client(), init = options(signal);
  const unknown = "Revocation could not be confirmed. Refresh and check the status before trying again.";
  try {
    const proof = await api.GET("/bff/api/v1/authorizations/antiforgery/token", init);
    if (!object(proof.data, ["requestToken"]) || typeof proof.data.requestToken !== "string" ||
        !/^[A-Za-z0-9_-]{1,4096}$/u.test(proof.data.requestToken) || Date.now() >= deadline) return "Sign in again before revoking access.";
    const { data, response } = await api.POST("/bff/api/v1/authorizations/{id}/revoke", { ...init,
      params: { path: { id }, header: { "X-CSRF-TOKEN": proof.data.requestToken } }, body: { reason, confirmed: true } });
    if (response.status === 403) return "Revocation requires permission and recent MFA. Sign in again or contact an administrator.";
    if (response.status === 404) return "This authorization is no longer available.";
    return object(data, ["authorizationId", "status", "expiresAt"]) && data.authorizationId === id && data.status === "revoked" &&
      utc(data.expiresAt) > Date.now() && deadline > Date.now() ? "Authorization revoked." : unknown;
  } catch { return unknown; }
}
