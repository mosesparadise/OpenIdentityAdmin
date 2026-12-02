import { observePage, object, type CollectionState, type Query, type Result } from "../Collection/observation";
import type { components } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";

export type Application = components["schemas"]["ApplicationSummary"];
export type ApplicationState = CollectionState<Application>;
const itemFields = ["id", "clientId", "displayName", "clientType"];

/** Verifies literal client identities and the exact public application projection. */
export function observe(result: Result, query: Query, now: number): ApplicationState {
  return observePage(result, query, now, "hasNextPage", item => {
    if (!object(item, itemFields) || !text(item.id, 400) || !text(item.clientId, 100) ||
        !optionalText(item.displayName, 200) || !optionalText(item.clientType, 50) || !item.clientId.startsWith(query.search)) return null;
    return { id: item.id, clientId: item.clientId, displayName: item.displayName, clientType: item.clientType };
  });
}
/** Preserves literal identifiers without trimming or interpreting their contents. */
function text(value: unknown, maximum: number): value is string { return typeof value === "string" && value.length > 0 && value.length <= maximum; }
/** Accepts nullable display metadata without converting missing fields to invented labels. */
function optionalText(value: unknown, maximum: number): value is string | null { return value === null || typeof value === "string" && value.length <= maximum; }
