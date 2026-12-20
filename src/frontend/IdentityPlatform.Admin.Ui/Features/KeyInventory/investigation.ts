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
