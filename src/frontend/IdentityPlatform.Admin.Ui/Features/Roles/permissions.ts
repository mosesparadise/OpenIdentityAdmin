import createClient from "openapi-fetch";
import type { paths } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { bounded } from "../Applications/Editor/client";
import { utc } from "../Applications/Editor/input";
import { object } from "../Collection/observation";
import { addressableUser as addressableRole } from "../Users/profile";

export { addressableRole };

const route = "/bff/api/v1/roles/{id}/permissions";
const proofRoute = "/bff/api/v1/roles/permissions/antiforgery/token";
const confirmationPath = "/account/administrator/roles/permissions/confirm";
const tokenLifetimeMs = 300_000;
const maximumBundleSize = 12;
const maximumPermissionLength = 64;
type Details = paths[typeof route]["get"]["responses"][200]["content"]["application/json"];
type Change = paths[typeof route]["put"]["requestBody"]["content"]["application/json"];
type Pending = paths[typeof route]["put"]["responses"][202]["content"]["application/json"];
export type PermissionView = { id: Details["roleId"]; name: Details["roleName"]; allowed: Details["allowed"]; granted: Details["granted"]; expires: number; tag: string };
export const unknownPreparation = "Preparation could not be confirmed. Reload the role permissions before continuing.";
const unavailable = "Role permissions are unavailable. Reload to try again.";

export function specialist(name: string): boolean {
  return ["ApplicationAdministrator", "IdentityAdministrator", "Auditor"].includes(name);
}
function orderedPermissions(values: unknown): values is string[] {
  return Array.isArray(values) && values.length <= maximumBundleSize && values.every((value, index) =>
    typeof value === "string" && /^[a-z]+\.[a-z]+$/u.test(value) && value.length <= maximumPermissionLength && (!index || values[index - 1] < value));
}

/** Keeps the actual granted set, including an empty one, separate from the specialist role's allowed choices. */
export function observePermissions(id: string, data: unknown, tag: string | null, now: number): PermissionView | null {
  if (!object(data, ["roleId", "roleName", "allowed", "granted", "expiresAt"]) || !addressableRole(id) || data.roleId !== id ||
      typeof data.roleName !== "string" || !specialist(data.roleName) || !tag || !/^"[a-f0-9]{64}"$/u.test(tag)) return null;
  const { allowed, granted } = data;
  const expires = utc(data.expiresAt);
  if (!orderedPermissions(allowed) || !allowed.length || !orderedPermissions(granted) || !granted.every(permission => allowed.includes(permission)) ||
      !(expires > now && expires <= now + tokenLifetimeMs)) return null;
  return { id, name: data.roleName, allowed, granted, tag, expires };
}

/** The BFF supplies the configured issuer. Accept only its canonical HTTPS confirmation route carrying a single opaque locator. */
function pendingDestination(data: Pending | undefined, deadline: number, now: number) {
  if (!object(data, ["confirmationUrl", "expiresAt"]) || typeof data.confirmationUrl !== "string") return null;
  const url = new URL(data.confirmationUrl);
  const expires = utc(data.expiresAt);
  if (url.protocol !== "https:" || url.username || url.password || url.hash || url.pathname !== confirmationPath ||
      !/^\?Intent=[a-f0-9]{32}$/u.test(url.search) || data.confirmationUrl !== url.origin + confirmationPath + url.search ||
      !(expires > now && expires <= deadline)) return null;
  return { destination: url.href, expires };
}

function failure(status: number, sent: boolean) {
  switch (status) {
    case 400: return "The permission request was rejected. Reload and review the role.";
    case 401: return "Sign in again to review role permissions.";
    case 403: return "Managing role permissions requires both role-permission and administrator-assignment access.";
    case 404: return "This specialist role is unavailable.";
    case 409: return "This change cannot be prepared. Reload the current role permissions.";
    case 412: case 428: return "The role permissions changed. Reload and review the current grants.";
    default: return sent ? unknownPreparation : unavailable;
  }
}
const client = () => createClient<paths>({ baseUrl: window.location.origin, fetch: bounded });
const options = (signal: AbortSignal) => ({ credentials: "same-origin", cache: "no-store", redirect: "error",
  signal: AbortSignal.any([signal, AbortSignal.timeout(10_000)]) } as const);
function target(id: string) {
  const segment = encodeURIComponent(id).replace(/[!'()*]/g, c => "%" + c.charCodeAt(0).toString(16).toUpperCase());
  return () => window.location.origin + "/bff/api/v1/roles/" + segment + "/permissions";
}

export async function readPermissions(id: string, deadline: number, signal: AbortSignal): Promise<PermissionView | string> {
  if (!addressableRole(id)) return failure(400, false);
  const request = options(signal);
  try {
    if (request.signal.aborted || Date.now() >= deadline) return failure(401, false);
    const result = await client().GET(route, { ...request, pathSerializer: target(id), params: { path: { id } } });
    if (result.response.status !== 200) return failure(result.response.status, false);
    const now = Date.now();
    if (request.signal.aborted || now >= deadline) return failure(401, false);
    return observePermissions(id, result.data, result.response.headers.get("etag"), now) ?? unavailable;
  } catch { return unavailable; }
}

/** A fresh purpose-specific proof and the original strong tag authorize only preparation of the selected change. */
export async function preparePermission(view: PermissionView, permission: string, deadline: number, signal: AbortSignal,
  onSend: () => void): Promise<{ destination: string; expires: number } | string> {
  const { id } = view;
  if (!addressableRole(id) || !view.allowed.includes(permission)) return failure(400, false);
  const api = client(), request = options(signal);
  const limit = Math.min(view.expires, deadline);
  const live = () => !request.signal.aborted && Date.now() < limit;
  let sent = false;
  try {
    if (!live()) return failure(401, false);
    const proof = await api.GET(proofRoute, request);
    if (proof.response.status !== 200) return failure(proof.response.status, false);
    if (!object(proof.data, ["requestToken"]) || typeof proof.data.requestToken !== "string" || !/^[A-Za-z0-9_-]{1,4096}$/u.test(proof.data.requestToken)) return unavailable;
    if (!live()) return failure(401, false);
    const change: Change = { permission, add: !view.granted.includes(permission) };
    sent = true; onSend();
    const result = await api.PUT(route, { ...request, pathSerializer: target(id), body: change,
      params: { path: { id }, header: { "If-Match": view.tag, "X-CSRF-TOKEN": proof.data.requestToken } } });
    if (result.response.status !== 202) return failure(result.response.status, sent);
    if (!live() || result.response.headers.has("Location") || result.response.headers.has("ETag")) return unknownPreparation;
    return pendingDestination(result.data, limit, Date.now()) ?? unknownPreparation;
  } catch { return failure(503, sent); }
}
