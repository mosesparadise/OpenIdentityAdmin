import createClient from "openapi-fetch";
import type { paths } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { bounded } from "../Applications/Editor/client";
import { utc } from "../Applications/Editor/input";
import { object, validText } from "../Collection/observation";
import { addressableUser } from "./profile";
import { userTarget } from "./profileClient";

const route = "/bff/api/v1/users/{id}/claims";
const proofRoute = "/bff/api/v1/users/claims/antiforgery/token";
export type Claim = paths[typeof route]["post"]["requestBody"]["content"]["application/json"];
type Details = paths[typeof route]["get"]["responses"][200]["content"]["application/json"];
export type ClaimView = Pick<Details, "id" | "userName" | "options" | "assignments"> & { tag: string; expires: number };
export const assignmentLimit = 128;
export const unknownAssignment = "The assignment could not be confirmed. Reload claims to check the account.";
const catalogueLimit = 16;
const valueLimit = 64;
const tokenLifetimeMs = 300_000;

export function containsClaim(assignments: Claim[], claim: Claim): boolean {
  return assignments.some(pair => pair.type === claim.type && pair.value === claim.value);
}

function validOptions(data: unknown): data is Details["options"] {
  if (!Array.isArray(data) || data.length > catalogueLimit) return false;
  return data.every((option, i) => object(option, ["type", "values"]) && typeof option.type === "string" &&
    /^[a-z][a-z0-9-]{0,31}$/u.test(option.type) && (!i || data[i - 1].type < option.type) &&
    Array.isArray(option.values) && option.values.length > 0 && option.values.length <= catalogueLimit &&
    option.values.every((value, j, values) => validText(value, valueLimit) && (!j || values[j - 1] < value)));
}

function validAssignments(data: unknown, options: Details["options"]): data is Claim[] {
  if (!Array.isArray(data) || data.length > assignmentLimit) return false;
  return data.every((pair, i) => {
    if (!object(pair, ["type", "value"]) || typeof pair.type !== "string" || typeof pair.value !== "string") return false;
    const { type, value } = pair;
    const previous = data[i - 1];
    if (i && (previous.type > type || (previous.type === type && previous.value >= value))) return false;
    return options.some(option => option.type === type && option.values.includes(value));
  });
}

/** Only the current catalogue and its exact, ordered, ordinary account projection may enter React state. */
export function observeClaims(id: string, data: unknown, tag: string | null, now: number): ClaimView | null {
  if (!addressableUser(id) || !object(data, ["id", "userName", "options", "assignments", "decisionExpiresAtUtc"]) ||
      data.id !== id || !validText(data.userName, 256) || !tag || !/^"[a-f0-9]{64}"$/u.test(tag) ||
      !validOptions(data.options) || !validAssignments(data.assignments, data.options)) return null;
  const expires = utc(data.decisionExpiresAtUtc);
  if (!(expires > now && expires <= now + tokenLifetimeMs)) return null;
  return { id, userName: data.userName, options: data.options, assignments: data.assignments, tag, expires };
}

function failure(status: number, dispatched: boolean): string {
  switch (status) {
    case 400: return "The assignment was rejected. Reload claims and select a current option.";
    case 401: return "Sign in again and reload the account’s claims.";
    case 403: return "Viewing claims requires user-management permission. Assignment also requires recent MFA.";
    case 404: return "The account could not be found.";
    case 409: return "Claim assignment is unavailable for this account or selection. Reload its claims.";
    case 412: case 428: return "The account or claim catalogue has changed. Reload claims and review the assignment again.";
    default: return dispatched ? unknownAssignment : "Claims are unavailable. Reload to try again.";
  }
}

type Change = { original: ClaimView; claim: Claim; onSend(): void };

function confirmed(view: ClaimView, { original, claim }: Change) {
  return view.id === original.id && view.userName === original.userName && view.tag !== original.tag &&
    view.options.length === original.options.length && view.options.every((o, i) => {
      const before = original.options[i];
      return o.type === before.type && o.values.length === before.values.length && o.values.every((value, j) => value === before.values[j]);
    }) && view.assignments.length === original.assignments.length + 1 && containsClaim(view.assignments, claim) &&
    original.assignments.every(pair => containsClaim(view.assignments, pair));
}

/** Binds one selected pair to the reviewed target, version and fresh claim-specific proof. */
export async function loadClaims(id: string, deadline: number, signal: AbortSignal, change?: Change): Promise<ClaimView | string> {
  if (!addressableUser(id)) return failure(400, false);
  const client = createClient<paths>({ baseUrl: window.location.origin, fetch: bounded });
  const options = { credentials: "same-origin", cache: "no-store", redirect: "error",
    signal: AbortSignal.any([signal, AbortSignal.timeout(10_000)]) } as const;
  const target = { ...options, pathSerializer: () => userTarget(id) + "/claims", params: { path: { id } } };
  let dispatched = false;
  const live = () => !options.signal.aborted && Date.now() < Math.min(deadline, change?.original.expires ?? deadline);
  try {
    if (!live()) return failure(401, false);
    let result;
    if (change) {
      const { claim, original } = change;
      if (original.id !== id || original.assignments.length >= assignmentLimit || containsClaim(original.assignments, claim) ||
          !original.options.some(option => option.type === claim.type && option.values.includes(claim.value))) return failure(409, false);
      const proof = await client.GET(proofRoute, options);
      if (proof.response.status !== 200) return failure(proof.response.status, false);
      if (!object(proof.data, ["requestToken"]) || typeof proof.data.requestToken !== "string" ||
          !/^[A-Za-z0-9_-]{1,4096}$/u.test(proof.data.requestToken)) return failure(503, false);
      if (!live()) return failure(401, false);
      dispatched = true; change.onSend();
      result = await client.POST(route, { ...target, body: { type: claim.type, value: claim.value },
        params: { path: { id }, header: { "If-Match": original.tag, "X-CSRF-TOKEN": proof.data.requestToken } } });
    } else result = await client.GET(route, target);
    if (result.response.status !== 200) return failure(result.response.status, dispatched);
    const view = observeClaims(id, result.data, result.response.headers.get("etag"), Date.now());
    if (!view || !live() || (change && !confirmed(view, change))) return failure(503, dispatched);
    return view;
  } catch { return failure(503, dispatched); }
}
