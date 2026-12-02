import { readPage } from "../Collection/client";
import type { Query } from "../Collection/observation";

export function readApplications(query: Query, signal: AbortSignal) {
  return readPage("/bff/api/v1/applications", query, signal);
}

export function readRetiredApplications(query: Query, signal: AbortSignal) {
  return readPage("/bff/api/v1/retired-applications", query, signal);
}
