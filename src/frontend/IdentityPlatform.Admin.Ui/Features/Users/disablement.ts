import createClient from "openapi-fetch";
import type { paths, components } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { bounded } from "../Applications/Editor/client";
import { utc } from "../Applications/Editor/input";
import { object, validText } from "../Collection/observation";
import { addressableUser } from "./profile";

const route = "/bff/api/v1/users/{id}/disable";
const proofRoute = "/bff/api/v1/users/disable/antiforgery/token";
export const unknownOutcome = "Disablement could not be confirmed. Reload the account status before trying again.";
export type DisableReason = components["schemas"]["DisableUser"]["reason"];
export type Status = { userName: string; enabled: boolean; tag: string; expires: number };

/** Validates the exact reviewed subject and rejects extra personal data or an expired receipt. */
export function observeStatus(data: unknown, id: string, tag: string | null, now: number): Status | null {
  if (!object(data, ["id", "userName", "enabled", "expiresAt"]) || data.id !== id || !addressableUser(id) ||
      !validText(data.userName, 256) || typeof data.enabled !== "boolean" || !tag || !/^"[0-9a-f]{64}"$/u.test(tag)) return null;
  const expires = utc(data.expiresAt);
  return expires > now && expires <= now + 300_000 ? { userName: data.userName, enabled: data.enabled, tag, expires } : null;
}

function failure(code: number, sent: boolean) {
  switch (code) {
    case 400: return "The disablement request was rejected. Reload and review the account.";
    case 401: return "Sign in again and review the current account status.";
    case 403: return "Account disablement requires permission to disable users and recent MFA.";
    case 404: return "The account could not be found.";
    case 409: return "This account is unavailable for disablement.";
    case 412: case 428: return "The account changed. Reload and review its current status.";
    default: return sent ? unknownOutcome : "Account status is unavailable. Reload to try again.";
  }
}

/** Sends a single confirmed conditional change after acquiring a fresh account-purpose proof. */
export async function accountStatus(id: string, deadline: number, signal: AbortSignal,
  change?: { reason: DisableReason; original: Status; onSend(): void }): Promise<Status | string> {
  if (!addressableUser(id)) return failure(400, false);
  const client = createClient<paths>({ baseUrl: window.location.origin, fetch: bounded });
  const options = { credentials: "same-origin", cache: "no-store", redirect: "error",
    signal: AbortSignal.any([signal, AbortSignal.timeout(10_000)]) } as const;
  const segment = encodeURIComponent(id).replace(/[!'()*]/g, c => "%" + c.charCodeAt(0).toString(16).toUpperCase());
  const pathSerializer = () => window.location.origin + "/bff/api/v1/users/" + segment + "/disable";
  let sent = false;
  try {
    if (options.signal.aborted || Date.now() >= deadline) return failure(401, false);
    let result;
    if (change) {
      if (!change.original.enabled || !["security", "offboarding"].includes(change.reason)) return failure(400, false);
      const proof = await client.GET(proofRoute, options);
      if (proof.response.status !== 200) return failure(proof.response.status, false);
      if (!object(proof.data, ["requestToken"]) || typeof proof.data.requestToken !== "string" ||
          !/^[A-Za-z0-9_-]{1,4096}$/u.test(proof.data.requestToken)) return failure(503, false);
      if (options.signal.aborted || Date.now() >= Math.min(deadline, change.original.expires)) return failure(401, false);
      sent = true; change.onSend();
      result = await client.POST(route, { ...options, pathSerializer, params: { path: { id },
        header: { "If-Match": change.original.tag, "X-CSRF-TOKEN": proof.data.requestToken } }, body: { reason: change.reason, confirmed: true } });
    } else {
      result = await client.GET(route, { ...options, pathSerializer, params: { path: { id } } });
    }
    if (result.response.status !== 200) return failure(result.response.status, sent);
    const now = Date.now();
    const view = observeStatus(result.data, id, result.response.headers.get("etag"), now);
    if (!view || now >= deadline || options.signal.aborted ||
        (change && (view.enabled || view.tag === change.original.tag || view.userName !== change.original.userName))) return failure(503, sent);
    return view;
  } catch { return failure(503, sent); }
}
