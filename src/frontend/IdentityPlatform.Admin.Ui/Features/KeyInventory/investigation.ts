import { inventory } from "./english";
import type { Entry } from "./client";

export type Filters = { purpose: string; role: string; validity: string };
export const all: Filters = { purpose: "", role: "", validity: "" };

/** Retain the authoritative projection and filter only the displayed rows. */
export function matching(items: Entry[], filters: Filters) {
  return items.filter(({ certificate, validity }) =>
    (!filters.purpose || filters.purpose === certificate.purpose) &&
    (!filters.role || filters.role === certificate.role) &&
    (!filters.validity || filters.validity === validity));
}

/** Retained certificates can still be needed for validation and decryption after expiry. */
export function alerts(items: Entry[], observedAt: number) {
  const expired = items.filter(item => item.validity === "Expired").length;
  const expiring = items.filter(item => item.certificate.notAfter > observedAt && item.certificate.notAfter - observedAt <= 30 * 86400).length;
  const active = items.some(item => item.certificate.role === "Active" && item.validity !== "Valid");
  const guidance = active ? inventory.urgent : expired + expiring ? inventory.attention : inventory.clearWindow;
  return { expired, expiring, guidance };
}
