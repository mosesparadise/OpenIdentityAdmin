import createClient from "openapi-fetch";
import type { components, paths } from "../../../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { bounded, editorClient } from "../client";
import { addressable, keyedWebProfile } from "../input";
import { object, observe, version, type Observed } from "../observation";
import { assignment } from "../Scopes/observation";

export type Change = components["schemas"]["ConsentChange"];
export type Review = components["schemas"]["ConsentReview"];
const route = "/bff/api/v1/applications/{id}/consent-policy";
const fields = ["application", "additionalScopes", "mode", "policyVersion", "subjects", "current", "proposedMode", "resolvedSubjects", "review", "expiresAt"];
const same = (left: unknown, right: unknown) => JSON.stringify(left) === JSON.stringify(right);

/** Account IDs are opaque, ordinal and distinct. Never look up a user by email or normalize an identifier. */
export function population(mode: string, ids: string[]): boolean {
  if (!Array.isArray(ids)) return false;
  if (mode !== "external") return (mode === "offline" || mode === "explicit" || mode === "first-party") && ids.length === 0;
  return ids.length >= 1 && ids.length <= 16 && new Set(ids).size === ids.length &&
    ids.every(id => typeof id === "string" && id !== "." && id !== ".." && id === id.trim() &&
      id.length >= 1 && id.length <= 450 && !/[\p{Cc}/\\]/u.test(id));
}

/** Validate both resource-bound versions and the complete safe projection before presenting a confirmation. */
async function checked(dto: Review, tag: string | null, base: Observed, change?: Change): Promise<boolean> {
  const id = base.details.id, now = Date.now();
  if (!object(dto, fields) || typeof dto.current !== "boolean" || !population(dto.mode, dto.subjects) ||
      !await version(dto.policyVersion, id, false) || !await assignment({ status: 200, etag: tag,
        value: { applicationId: id, scopes: dto.additionalScopes, expiresAt: dto.expiresAt } }, id, now)) return false;
  const value = await observe({ status: 200, etag: tag, value: dto.application }, id, now);
  if (!value || !value.details.editable || !["managed-web-v1", keyedWebProfile].includes(value.details.profile ?? "") ||
      dto.application.expiresAt !== dto.expiresAt || !same({ ...value.details, expiresAt: base.details.expiresAt }, base.details)) return false;
  if (change && !change.confirmed) return tag === base.etag && change.policyVersion === dto.policyVersion &&
    change.mode === dto.proposedMode && same(change.subjects, dto.resolvedSubjects) &&
    typeof dto.review === "string" && /^[A-F0-9]{64}$/.test(dto.review);
  if (dto.proposedMode !== "" || dto.review !== "" || !same(dto.resolvedSubjects, [])) return false;
  if (!change) return tag === base.etag;
  const revision = (etag: string) => BigInt(etag.slice(66, -1));
  return dto.current && dto.mode === change.mode && same(dto.subjects, change.subjects) &&
    revision(tag!) === revision(base.etag!) + 1n && revision(dto.policyVersion) === revision(change.policyVersion) + 1n;
}

/** Fetch fresh application-purpose proof for each submission and send exactly once, preserving the displayed versions. */
export async function send(base: Observed, live: () => boolean, signal: AbortSignal, change?: Change) {
  const id = base.details.id;
  if (!base.etag || !addressable(id) || !live()) throw new Error();
  const client = createClient<paths>({ baseUrl: window.location.origin, fetch: bounded });
  const pathSerializer = () => window.location.origin + route.replace("{id}", () => encodeURIComponent(id)
    .replace(/[!'()*]/g, c => "%" + c.charCodeAt(0).toString(16).toUpperCase()));
  const options = { pathSerializer, signal: AbortSignal.any([signal, AbortSignal.timeout(10000)]),
    credentials: "same-origin", cache: "no-store", redirect: "error" } as const;
  const write = async (body: Change, etag: string) => {
    const proof = await editorClient().token(options.signal);
    if (proof.status !== 200 || !object(proof.value, ["requestToken"]) || typeof proof.value.requestToken !== "string" ||
        !/^[A-Za-z0-9_-]{1,4096}$/.test(proof.value.requestToken) || !live()) throw new Error();
    const request = { ...options, params: { path: { id }, header: { "If-Match": etag, "X-CSRF-TOKEN": proof.value.requestToken } }, body };
    return body.confirmed ? client.PUT(route, request) : client.POST(route, request);
  };
  const { data, response } = change ? await write(change, base.etag) : await client.GET(route, { ...options, params: { path: { id } } });
  if (response.status !== 200) return { status: response.status };
  if (!data || !await checked(data, response.headers.get("etag"), base, change)) throw new Error();
  return { status: response.status, data };
}
