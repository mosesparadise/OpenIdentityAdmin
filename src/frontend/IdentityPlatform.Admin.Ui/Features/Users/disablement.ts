import createClient from "openapi-fetch";
import type { paths, components } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { bounded } from "../Applications/Editor/client";
import { utc } from "../Applications/Editor/input";
import { object, validText } from "../Collection/observation";
import { addressableUser } from "./profile";

const route = "/bff/api/v1/users/{id}/disable";
export type AccountActionKind = "disable" | "unlock" | "recover";
const recoveryRoute = "/bff/api/v1/users/{id}/recovery-requests";
const recoveryProof = "/bff/api/v1/users/recovery-requests/antiforgery/token";
export const unknownRecovery = "Recovery could not be confirmed. Reload the account before trying again.";
const unlockRoute = "/bff/api/v1/users/{id}/unlock";
const unlockProof = "/bff/api/v1/users/unlock/antiforgery/token";
export const unknownUnlock = "Unlock could not be confirmed. Reload the account status before trying again.";
const proofRoute = "/bff/api/v1/users/disable/antiforgery/token";
export const unknownOutcome = "Disablement could not be confirmed. Reload the account status before trying again.";
export type DisableReason = components["schemas"]["DisableUser"]["reason"];
export type Status = { locked?: boolean; userName: string; enabled: boolean; tag: string; expires: number };

/** Validates the exact reviewed subject and rejects extra personal data or an expired receipt. */
export function observeStatus(data: unknown, id: string, tag: string | null, now: number, unlock = false): Status | null {
  if (!object(data, unlock ? ["id", "userName", "enabled", "locked", "expiresAt"] : ["id", "userName", "enabled", "expiresAt"]) || data.id !== id || !addressableUser(id) ||
      !validText(data.userName, 256) || typeof data.enabled !== "boolean" || !tag || !/^"[0-9a-f]{64}"$/u.test(tag)) return null;
  if (unlock && typeof data.locked !== "boolean") return null;
  const expires = utc(data.expiresAt);
  return expires > now && expires <= now + 300_000 ? { userName: data.userName, enabled: data.enabled, tag, expires, ...(unlock ? { locked: data.locked as boolean } : {}) } : null;
}

function failure(code: number, sent: boolean, action: AccountActionKind) {
  const unlock = action === "unlock";
  if (action === "recover") {
    if (code === 403) return "Requesting recovery requires the recovery permission and recent MFA.";
    if (code === 400 || code === 409) return "Recovery is unavailable for this account.";
    if (code === 503 || !code) return sent ? unknownRecovery : "Recovery is unavailable. Reload the account to try again.";
  }
  switch (code) {
    case 400: return unlock ? "The unlock request was rejected. Review the account again." : "The disablement request was rejected. Reload and review the account.";
    case 401: return "Sign in again and review the current account status.";
    case 403: return unlock ? "Unlock requires permission to unlock users and recent MFA." : "Account disablement requires permission to disable users and recent MFA.";
    case 404: return "The account could not be found.";
    case 409: return unlock ? "This account has no eligible sign-in lock to clear." : "This account is unavailable for disablement.";
    case 412: case 428: return "The account changed. Reload and review its current status.";
    default: return sent ? (unlock ? unknownUnlock : unknownOutcome) : "Account status is unavailable. Reload to try again.";
  }
}

/** Sends a single confirmed conditional change after acquiring a fresh account-purpose proof. */
export async function accountStatus(id: string, deadline: number, signal: AbortSignal,
  change?: { reason?: DisableReason; original: Status; onSend(): void }, action: AccountActionKind = "disable"): Promise<Status | string> {
  const unlock = action === "unlock";
  const recover = action === "recover";
  const fail = (code: number, sent: boolean) => failure(code, sent, action);
  if (!addressableUser(id)) return fail(400, false);
  const client = createClient<paths>({ baseUrl: window.location.origin, fetch: bounded });
  const options = { credentials: "same-origin", cache: "no-store", redirect: "error",
    signal: AbortSignal.any([signal, AbortSignal.timeout(10_000)]) } as const;
  const segment = encodeURIComponent(id).replace(/[!'()*]/g, c => "%" + c.charCodeAt(0).toString(16).toUpperCase());
  const pathSerializer = () => window.location.origin + "/bff/api/v1/users/" + segment + (recover ? "/recovery-requests" : unlock ? "/unlock" : "/disable");
  let sent = false;
  try {
    if (options.signal.aborted || Date.now() >= deadline) return fail(401, false);
    let result;
    if (change) {
      if (!change.original.enabled || (unlock ? change.original.locked !== true : !recover && (!change.reason || !["security", "offboarding"].includes(change.reason)))) return fail(400, false);
      const proof = await client.GET(recover ? recoveryProof : unlock ? unlockProof : proofRoute, options);
      if (proof.response.status !== 200) return fail(proof.response.status, false);
      if (!object(proof.data, ["requestToken"]) || typeof proof.data.requestToken !== "string" ||
          !/^[A-Za-z0-9_-]{1,4096}$/u.test(proof.data.requestToken)) return fail(503, false);
      if (options.signal.aborted || Date.now() >= Math.min(deadline, change.original.expires)) return fail(401, false);
      sent = true; change.onSend();
      const request = { ...options, pathSerializer, params: { path: { id },
        header: { "If-Match": change.original.tag, "X-CSRF-TOKEN": proof.data.requestToken } } };
      result = recover ? await client.POST(recoveryRoute, { ...request, body: { confirmed: true } }) :
        unlock ? await client.POST(unlockRoute, { ...request, body: { confirmed: true } }) :
        await client.POST(route, { ...request, body: { reason: change.reason!, confirmed: true } });
    } else {
      result = await client.GET(recover ? recoveryRoute : unlock ? unlockRoute : route, { ...options, pathSerializer, params: { path: { id } } });
    }
    if (result.response.status !== 200) return fail(result.response.status, sent);
    const now = Date.now();
    const view = observeStatus(result.data, id, result.response.headers.get("etag"), now, unlock);
    if (!view || now >= deadline || options.signal.aborted ||
        (change && ((recover ? !view.enabled : unlock ? !view.enabled || view.locked !== false : view.enabled) || (recover ? view.tag !== change.original.tag : view.tag === change.original.tag) || view.userName !== change.original.userName))) return fail(503, sent);
    return view;
  } catch { return fail(503, sent); }
}
