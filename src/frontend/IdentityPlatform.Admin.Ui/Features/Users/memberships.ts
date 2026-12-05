import createClient from "openapi-fetch";
import type { paths, components } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { bounded } from "../Applications/Editor/client";
import { utc } from "../Applications/Editor/input";
import { object, validText } from "../Collection/observation";
import { addressableUser } from "./profile";
import { profileClient } from "./profileClient";

type Role = components["schemas"]["AssignedRole"];
export type Membership = { roles: Role[]; tag: string; expires: number };
const route = "/bff/api/v1/users/{id}/roles";
export const unknownOutcome = "Assignment could not be confirmed. Reload memberships before trying again.";

/** Accepts only the selected user's full ordered role set, a strong validator and a live bounded deadline. */
export function observeMembership(id: string, data: unknown, tag: string | null, now: number): Membership | null {
  if (!object(data, ["userId", "roles", "expiresAt"]) || data.userId !== id || !addressableUser(id) ||
      !tag || !/^"[a-f0-9]{64}"$/u.test(tag) || !Array.isArray(data.roles) || data.roles.length > 64) return null;
  const expires = utc(data.expiresAt);
  if (!(expires > now && expires <= now + 300_000)) return null;
  const roles: Role[] = [];
  for (const role of data.roles) {
    if (!object(role, ["id", "name"]) || !validText(role.id, 450) || !validText(role.name, 256, true) ||
        (roles.length && roles[roles.length - 1].id >= role.id)) return null;
    roles.push({ id: role.id, name: role.name });
  }
  return { roles, tag, expires };
}

function failure(status: number, sent: boolean) {
  switch (status) {
    case 400: return "The request was rejected. Check the role ID and reload memberships.";
    case 401: return sent ? "Sign in again and check the user’s memberships before resubmitting." : "Sign in again to manage memberships.";
    case 403: return "Managing memberships requires user-management permission. Assignment also requires recent MFA.";
    case 404: return "The requested user or role could not be found.";
    case 409: return "This assignment is unavailable. The account or role may be protected, the role already assigned, or the membership limit reached. Check that the username is valid in the profile editor.";
    case 412: case 428: return "Memberships have changed. Reload and review them before assigning a role.";
    default: return sent ? unknownOutcome : "Memberships are unavailable. Reload to check again.";
  }
}

/** Uses only the selected account, original tag and current cookie session for the single write. */
export async function loadMembership(id: string, deadline: number, signal: AbortSignal, change?: { roleId: string; original: Membership; onSend: () => void }): Promise<Membership | string> {
  if (!addressableUser(id)) return failure(400, false);
  const client = createClient<paths>({ baseUrl: window.location.origin, fetch: bounded });
  const segment = encodeURIComponent(id).replace(/[!'()*]/g, c => "%" + c.charCodeAt(0).toString(16).toUpperCase());
  const options = { credentials: "same-origin", cache: "no-store", redirect: "error",
    pathSerializer: () => window.location.origin + "/bff/api/v1/users/" + segment + "/roles",
    signal: AbortSignal.any([signal, AbortSignal.timeout(10_000)]) } as const;
  let sent = false;
  try {
    if (options.signal.aborted || Date.now() >= deadline) return failure(401, false);
    let result;
    if (change) {
      const proof = await profileClient().proof(options.signal);
      if (options.signal.aborted || Date.now() >= Math.min(deadline, change.original.expires)) return failure(401, false);
      if (proof.status !== 200) return failure(proof.status, false);
      if (!object(proof.value, ["requestToken"]) || typeof proof.value.requestToken !== "string" ||
          !/^[A-Za-z0-9_-]{1,4096}$/u.test(proof.value.requestToken)) return failure(503, false);
      sent = true; change.onSend();
      result = await client.POST(route, { ...options, body: { roleId: change.roleId },
        params: { path: { id }, header: { "If-Match": change.original.tag, "X-CSRF-TOKEN": proof.value.requestToken } } });
    } else {
      result = await client.GET(route, { ...options, params: { path: { id } } });
    }
    if (result.response.status !== 200) return failure(result.response.status, sent);
    const now = Date.now();
    const view = observeMembership(id, result.data, result.response.headers.get("etag"), now);
    if (!view || options.signal.aborted || now >= deadline) return failure(503, sent);
    if (change && (change.original.tag === view.tag || view.roles.length !== change.original.roles.length + 1 ||
        !view.roles.some(role => role.id === change.roleId) ||
        !change.original.roles.every(old => view.roles.some(role => role.id === old.id && role.name === old.name)))) return unknownOutcome;
    return view;
  } catch { return failure(503, sent); }
}
