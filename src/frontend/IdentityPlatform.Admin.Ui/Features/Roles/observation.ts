import type { components } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { object, observePage, validText, type CollectionState, type Query, type Result } from "../Collection/observation";

type Role = components["schemas"]["RoleSummary"];
const fields = ["id", "name", "reserved"];

/** Retains only the three documented fields of a valid role until the server deadline. */
export function observeRoles(result: Result, query: Query, now: number): CollectionState<Role> {
  return observePage(result, query, now, "hasMore", row => {
    if (!object(row, fields) || !validText(row.id, 450) || !validText(row.name, 256, true) || typeof row.reserved !== "boolean") return null;
    return { id: row.id, name: row.name, reserved: row.reserved };
  });
}
