import { identifier } from "../Audit/client";
import type { Item, Page } from "./client";

const prefix = "#application=";
export function links(page: Page, item: Item) {
  const fragment = prefix + item.applicationId;
  return {
    application: page.canReadApplications ? (item.retired ? "/retired-applications" : "/applications") + fragment : undefined,
    audit: page.canReadAudit ? "/audit" + fragment : undefined
  };
}

/** Never forward a selector as a document query or accept a destination from the address bar. */
export function target(fragment: string) {
  const value = fragment.slice(prefix.length);
  return fragment.startsWith(prefix) && identifier(value) ? value : undefined;
}

export function clearTarget() {
  window.history.replaceState(null, "", window.location.pathname);
}
