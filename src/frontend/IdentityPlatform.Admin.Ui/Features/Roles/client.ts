import { readPage } from "../Collection/client";
import type { Query } from "../Collection/observation";

/** Reads roles through the generated same-origin cookie client. */
export function readRoles(query: Query, signal: AbortSignal) {
  return readPage("/bff/api/v1/roles", query, signal);
}
