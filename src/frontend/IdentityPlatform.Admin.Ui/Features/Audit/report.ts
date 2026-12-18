import { read, reportSize, type Page, type Query } from "./client";

export type Entry = Page["items"][number];
export type Breakdown = "action" | "outcome" | "day";
export type Selection = { by: Breakdown | "reference"; value: string };
export type Format = "json" | "csv";

/** Start at the newest match, even when the operator arrived from a later search page. */
export function reportQuery(query: Query, page: Page): Query {
  const { actor, target, action, outcome } = query;
  return { actor, target, action, outcome, ...(query.journal && { journal: query.journal }), pageSize: reportSize,
    from: page.from.slice(0, 19) + "Z", until: page.until.slice(0, 19) + "Z" };
}

function key(entry: Entry, by: Breakdown) {
  return by === "day" ? entry.occurredAt.slice(0, 10) : entry[by];
}

/** Keep discrete stored outcomes distinct and return active days in UTC order. */
export function counts(rows: Entry[], by: Breakdown) {
  const groups = new Map<string, number>();
  for (const row of rows) {
    const value = key(row, by);
    groups.set(value, (groups.get(value) ?? 0) + 1);
  }
  return [...groups].sort(([a, x], [b, y]) => by === "day" ? a.localeCompare(b) : y - x || a.localeCompare(b));
}

export function matching(rows: Entry[], selection?: Selection) {
  if (!selection) return rows;
  const { by, value } = selection;
  return rows.filter(row => by === "reference" ? row.correlation === value || row.relatedCorrelation === value : key(row, by) === value);
}

const columns = ["occurredAt", "action", "outcome", "actorType", "actorId", "targetType", "targetId",
  "correlation", "relatedCorrelation"] as const satisfies readonly (keyof Entry)[];

function project(row: Entry) {
  return Object.fromEntries(columns.map(column => [column, row[column]]));
}

function cell(value: string | null) {
  const text = value ?? "";
  if (/^[\s=+@-]|[\u0000-\u001f]/u.test(text)) throw new Error("Unsafe audit cell");
  return '"' + text.replaceAll('"', '""') + '"';
}

/** Export a closed set of columns. No paging position, authority deadline or request metadata is a file field. */
export function serialize(page: Page, format: Format, selection?: Selection, journal?: Query["journal"]) {
  const rows = matching(page.items, selection);
  if (!rows.length) throw new Error("Empty selection");
  if (format === "json") {
    return JSON.stringify({ journal, from: page.from, until: page.until, sampleSize: page.items.length,
      truncated: page.nextCursor !== null, events: rows.map(project) }, null, 2);
  }
  return [columns.join(","), ...rows.map(row => columns.map(column => cell(row[column])).join(","))].join("\r\n") + "\r\n";
}

function save(contents: string, format: Format, journal: Query["journal"]) {
  const type = format === "csv" ? "text/csv;charset=utf-8" : "application/json";
  const link = document.createElement("a");
  const url = URL.createObjectURL(new Blob([contents], { type }));
  try {
    link.href = url;
    link.download = (journal ? "audit-" + journal + "." : "audit-events.") + format;
    document.body.append(link);
    link.click();
  } finally {
    link.remove();
    window.setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
}

/** Reauthorize against the fixed window. A newer deadline cannot extend the reviewed result. */
export async function download(page: Page, query: Query, selection: Selection | undefined, format: Format,
  deadline: number, signal: AbortSignal): Promise<string | undefined> {
  const expired = "Audit results expired. Search again to check access.";
  if (signal.aborted || Date.now() >= deadline) return expired;
  const current = await read(reportQuery(query, page), signal);
  if (typeof current === "string") return current;
  if (page.nextCursor !== current.nextCursor ||
      JSON.stringify(page.items.map(project)) !== JSON.stringify(current.items.map(project))) {
    return "The matching events changed. Search again and review the new report before downloading.";
  }
  const contents = serialize(current, format, selection, query.journal);
  if (signal.aborted || Date.now() >= Math.min(deadline, Date.parse(current.expiresAt))) return expired;
  save(contents, format, query.journal);
}
