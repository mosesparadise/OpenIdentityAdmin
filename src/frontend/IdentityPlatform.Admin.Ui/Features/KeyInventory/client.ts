import createClient from "openapi-fetch";
import type { paths, components } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { bounded } from "../Applications/Editor/client";
import { utc } from "../Applications/Editor/input";
import { object } from "../Collection/observation";

export type Report = components["schemas"]["InventoryReport"];
export type Entry = components["schemas"]["InventoryEntry"];
export type Certificate = Entry["certificate"];
export const purposes = { Signing: "Token signing", Encryption: "Token encryption", Wrapping: "Data Protection wrapping" };
export const states = { NotYetValid: "Not yet valid", Valid: "Valid", Expiring: "Expires within 30 days", Expired: "Expired" };
export const unavailable = "Issuer inventory is unavailable. Check the reporting instance and refresh.";
const digest = (value: string) => typeof value === "string" && /^[0-9A-F]{64}$/.test(value);
const instant = (value: number) => Number.isSafeInteger(value) && value >= -62135596800 && value <= 253402300799;

function valid(row: Entry, at: number) {
  if (!object(row, ["certificate", "validity"])) return false;
  const c = row.certificate;
  if (!object(c, ["purpose", "role", "certificateSha256", "keySha256", "notBefore", "notAfter"]) ||
    typeof c.purpose !== "string" || !Object.hasOwn(purposes, c.purpose) || !["Active", "Staged", "Retiring"].includes(c.role) ||
    !digest(c.certificateSha256) || !digest(c.keySha256) || !instant(c.notBefore) || !instant(c.notAfter) || c.notBefore >= c.notAfter) return false;
  const expected = at >= c.notAfter ? "Expired" : at < c.notBefore ? "NotYetValid" :
    c.notAfter - at <= 30 * 86400 ? "Expiring" : "Valid";
  return row.validity === expected;
}

export function observed(report: Report, now: number) {
  if (!object(report, ["capturedAt", "observedAt", "expiresAt", "items"])) return false;
  const { capturedAt, observedAt, items } = report, deadline = utc(report.expiresAt);
  if (!instant(capturedAt) || capturedAt <= 0 || !instant(observedAt) || observedAt < capturedAt || observedAt - capturedAt >= 900 ||
    !(deadline > now && deadline > observedAt * 1000 && deadline <= Math.min(now + 300000, (capturedAt + 900) * 1000)) ||
    !Array.isArray(items) || items.length < 3 || items.length > 17 || !items.every(item => valid(item, observedAt))) return false;
  const rows = items.map(item => item.certificate);
  if (new Set(rows.map(c => c.keySha256)).size !== rows.length || new Set(rows.map(c => c.certificateSha256)).size !== rows.length) return false;
  return Object.keys(purposes).every(purpose => {
    const group = rows.filter(c => c.purpose === purpose);
    return group.filter(c => c.role === "Active").length === 1 && group.filter(c => c.role === "Retiring").length <= 4 &&
      group.filter(c => c.role === "Staged").length <= (purpose === "Wrapping" ? 0 : 1);
  });
}

export async function read(signal: AbortSignal): Promise<Report | string> {
  const client = createClient<paths>({ baseUrl: window.location.origin, fetch: bounded });
  const { response, data } = await client.GET("/bff/api/v1/key-inventory", {
    credentials: "same-origin", cache: "no-store", redirect: "error",
    signal: AbortSignal.any([signal, AbortSignal.timeout(10000)])
  });
  if (response.status === 401) return "Sign in again to inspect issuer certificates.";
  if (response.status === 403) return "You do not have permission to inspect issuer certificates.";
  return response.status === 200 && data && observed(data, Date.now()) ? data : unavailable;
}
