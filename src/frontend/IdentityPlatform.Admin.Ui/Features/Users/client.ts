import { readPage } from "../Collection/client";
import type { Query } from "../Collection/observation";

/** Reads the protected version-one browser directory through the generated BFF client. */
export function readUsers(query: Query, signal: AbortSignal) {
  return readPage("/bff/api/v1/users", query, signal);
}
