import { access, accessFeedback, subjectText } from "./english";
import createClient from "openapi-fetch";
import type { paths, components, operations } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { bounded } from "../Applications/Editor/client";
import { utc } from "../Applications/Editor/input";
import { object, validText } from "../Collection/observation";

export type Page = components["schemas"]["AccessPage"];
export type Query = NonNullable<operations["ListBrowserAuthorizations"]["parameters"]["query"]>;
export type Reason = components["schemas"]["RevokeAccess"]["reason"];
export const routes = {
  authorizations: "/bff/api/v1/authorizations", tokens: "/bff/api/v1/tokens", sessions: "/bff/api/v1/sessions"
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
      (view === "authorizations" ? typeof row.authorizationId === "string" && guid.test(row.authorizationId) : row.authorizationId === null) &&
      (row.subject === null || validText(row.subject, 450)) &&
      (view === "sessions" ? row.client === null : validText(row.client, 256)) &&
      validText(row.kind, 256) && validText(row.status, 256) && Number.isFinite(utc(row.createdAt)) &&
      (row.endsAt === null || Number.isFinite(utc(row.endsAt))));
}

/** Never retain a projection beyond either its live API or local browser deadline. */
export async function read(view: View, query: Query, signal: AbortSignal): Promise<Page | string> {
  const { response, data } = await client().GET(routes[view], { ...options(signal), params: { query } });
  if (response.status === 403) return accessFeedback.denied;
  if (response.status === 401) return accessFeedback.signIn;
  if (response.status === 400) return accessFeedback.invalid;
  return data && valid(data, view, Date.now()) ? data : access.unavailable;
}

/** Sends one confirmed command with a purpose-specific cookie proof. Ambiguous outcomes require a fresh read. */
export async function revoke(id: string, reason: Reason, deadline: number, signal: AbortSignal) {
  const api = client(), init = options(signal);
  const unknown = accessFeedback.unknown;
  try {
    const proof = await grantProof(api, init, deadline);
    if (!proof) return accessFeedback.signInToRevoke;
    const { data, response } = await api.POST("/bff/api/v1/authorizations/{id}/revoke", { ...init,
      params: { path: { id }, header: { "X-CSRF-TOKEN": proof } }, body: { reason, confirmed: true } });
    if (response.status === 403) return accessFeedback.revokeDenied;
    if (response.status === 404) return accessFeedback.missing;
    return object(data, ["authorizationId", "status", "expiresAt"]) && data.authorizationId === id && data.status === "revoked" &&
      utc(data.expiresAt) > Date.now() && deadline > Date.now() ? accessFeedback.revoked : unknown;
  } catch { return unknown; }
}

async function grantProof(api: ReturnType<typeof client>, init: ReturnType<typeof options>, deadline: number) {
    const proof = await api.GET("/bff/api/v1/authorizations/antiforgery/token", init);
    if (!object(proof.data, ["requestToken"]) || typeof proof.data.requestToken !== "string" ||
        !/^[A-Za-z0-9_-]{1,4096}$/u.test(proof.data.requestToken) || Date.now() >= deadline) return null;
    return proof.data.requestToken;
}

const subjects = "/bff/api/v1/subject-revocations";
export type Review = components["schemas"]["SubjectReview"];
type Command = components["schemas"]["SubjectRevocation"];
const version = /^"[0-9a-f]{64}-[1-9][0-9]{0,18}"$/u;
const count = (n: unknown): n is number => typeof n === "number" && Number.isInteger(n) && n >= 0 && n <= 2000;

function matches(value: Review, user: string, input?: Command) {
  const now = Date.now();
  if (!object(value, ["subject", "version", "grantCount", "job", "expiresAt"]) || value.subject !== user ||
      !validText(user, 450) || !count(value.grantCount) || !version.test(value.version) ||
      !(utc(value.expiresAt) > now && utc(value.expiresAt) <= now + 300000)) return false;
  const job = value.job;
  if (job === null) return !input;
  return object(job, ["id", "state", "failure", "processed", "total", "version", "statusUrl"]) &&
    guid.test(job.id) && version.test(job.version) && (!input?.resumeJobId || job.id === input.resumeJobId) &&
    job.statusUrl === subjects + "?jobId=" + job.id && count(job.processed) && count(job.total) && job.processed <= job.total &&
    ["queued", "processing", "succeeded", "stopped"].includes(job.state) &&
    (job.state === "succeeded") === (job.processed === job.total) &&
    (job.state === "stopped" ? ["authority", "clock", "target", "storage"].includes(job.failure) : job.failure === "none");
}

/** Read the latest job even after a lost response. Confirmation never causes an automatic retry. */
export async function subjectReview(user: string, signal: AbortSignal, deadline: number, input?: Command): Promise<Review | string> {
  const api = client(), init = options(signal);
  const unknown = input ? subjectText.unknown : accessFeedback.reviewUnavailable;
  try {
    const proof = input && await grantProof(api, init, deadline);
    if (input && !proof) return accessFeedback.signInToReview;
    const { response, data } = input && proof
      ? await api.POST(subjects, { ...init, params: { header: { "Idempotency-Key": crypto.randomUUID(), "X-CSRF-TOKEN": proof } }, body: input })
      : await api.GET(subjects, { ...init, params: { query: { user } } });
    if (response.status === 404) return accessFeedback.missingUser;
    if (response.status === 409) return accessFeedback.stale;
    if (response.status === 403 || response.status === 401) return accessFeedback.reviewDenied;
    return response.status === (input ? 202 : 200) && data && matches(data, user, input) && Date.now() < deadline ? data : unknown;
  } catch { return unknown; }
}
