import type { components } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { object, observePage, type CollectionState, type Query, type Result } from "../Collection/observation";

type UserSummary = components["schemas"]["UserSummary"];
const fields = ["id", "userName", "enabled"];

/** Accepts only complete bounded Identity display values; credentials and administrator grants have no wire fields. */
export function validText(value: unknown, maximum: number): value is string {
  return typeof value === "string" && value.length > 0 && value.length <= maximum &&
    !/^\p{White_Space}|\p{White_Space}$|[\p{Cc}\p{Cs}]/u.test(value);
}

/** Uses the server's Identity name normalization while validating every public row before displaying it. */
export function observeUsers(result: Result, query: Query, now: number): CollectionState<UserSummary> {
  return observePage(result, query, now, "hasMore", row => {
    if (!object(row, fields) || !validText(row.id, 450) || !validText(row.userName, 256) || typeof row.enabled !== "boolean") return null;
    return { id: row.id, userName: row.userName, enabled: row.enabled };
  });
}
