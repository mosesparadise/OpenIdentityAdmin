export type Query = { search: string; page: number; pageSize: number };
export type CollectionState<Item> =
  | { kind: "loading" | "expired" | "forbidden" | "unavailable" }
  | { kind: "ready"; items: Item[]; page: number; pageSize: number; hasNextPage: boolean; expires: number };
export type Result = { status: number; value?: unknown };
const timestamp = /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?(?:Z|\+00:00)$/;

/** Checks the finite public projection before retaining any collection data in memory. */
export function observePage<Item extends { id: string }>(result: Result, query: Query, now: number,
  nextField: "hasNextPage" | "hasMore", project: (value: unknown) => Item | null): CollectionState<Item> {
  const fields = ["items", "page", "pageSize", nextField, "expiresAt"];
  if (result.status === 401) return { kind: "expired" };
  if (result.status === 403) return { kind: "forbidden" };
  if (result.status !== 200 || !object(result.value, fields)) return { kind: "unavailable" };
  const dto = result.value;
  const hasNextPage = dto[nextField];
  if (dto.page !== query.page || dto.pageSize !== query.pageSize || typeof hasNextPage !== "boolean" ||
      !Array.isArray(dto.items) || dto.items.length > query.pageSize || (hasNextPage && dto.items.length !== query.pageSize) ||
      typeof dto.expiresAt !== "string" || !timestamp.test(dto.expiresAt)) return { kind: "unavailable" };
  const expires = Date.parse(dto.expiresAt);
  if (!Number.isFinite(expires) || new Date(expires).toISOString().slice(0, 19) !== dto.expiresAt.slice(0, 19) ||
      expires > now + 300_000) return { kind: "unavailable" };
  if (expires <= now) return { kind: "expired" };
  const items: Item[] = [];
  const ids = new Set<string>();
  for (const row of dto.items) {
    const item = project(row);
    if (!item || ids.has(item.id)) return { kind: "unavailable" };
    ids.add(item.id);
    items.push(item);
  }
  return { kind: "ready", items, page: query.page, pageSize: query.pageSize, hasNextPage, expires };
}
/** Requires the exact JSON object members, excluding arrays and missing fields. */
export function object(value: unknown, keys: string[]): value is Record<string, unknown> {
  return !!value && typeof value === "object" && !Array.isArray(value) &&
    Object.keys(value).length === keys.length && keys.every(key => Object.hasOwn(value, key));
}

/** Accepts only complete bounded Identity display values; credentials and administrator grants have no wire fields. */
export function validText(value: unknown, maximum: number, allowPadding = false): value is string {
  return typeof value === "string" && value.length > 0 && value.length <= maximum &&
    !/[\p{Cc}\p{Cs}]/u.test(value) &&
    (allowPadding ? /\P{White_Space}/u.test(value) : !/^\p{White_Space}|\p{White_Space}$/u.test(value));
}
