import createClient from "openapi-fetch";
import type { paths } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { bounded } from "../Applications/Editor/client";
import { utc } from "../Applications/Editor/input";
import { object } from "../Collection/observation";
import { identifier } from "../Audit/client";
import { empty, type Item, type Page } from "./client";

export const uncertain = "The result is unknown. Refresh and review the last check before trying again.";
const denied = "This check requires evaluation access and recent multi-factor authentication.";
const expired = "Access expired. Sign in again to run a check.";
export function eligible(page: Page, item: Item) {
  return page.canEvaluate && !item.retired && (item.leaseUntil === null || item.leaseUntil <= page.observedAt);
}

/** Consume one application proof for a single confirmed observation. Never replay after an ambiguous response. */
export async function evaluate(item: Item, deadline: number, cancellation: AbortSignal): Promise<string | null> {
  if (item.retired || !identifier(item.applicationId) || !(item.revision === empty || identifier(item.revision)) ||
    cancellation.aborted || Date.now() >= deadline) return expired;
  const client = createClient<paths>({ baseUrl: window.location.origin, fetch: bounded });
  const options = { credentials: "same-origin", cache: "no-store", redirect: "error",
    signal: AbortSignal.any([cancellation, AbortSignal.timeout(10000)]) } as const;
  const proof = await client.GET("/bff/api/v1/applications/antiforgery", options);
  if (proof.response.status === 401 || Date.now() >= deadline || options.signal.aborted) return expired;
  if (proof.response.status !== 200 || !proof.data || !object(proof.data, ["requestToken"]) ||
      typeof proof.data.requestToken !== "string" || !/^[A-Za-z0-9_-]{1,4096}$/u.test(proof.data.requestToken))
    return "Could not verify the request. Refresh before trying again.";
  const { data, response } = await client.POST("/bff/api/v1/configuration-health/{id}/evaluations", {
    ...options, params: { path: { id: item.applicationId }, header: {
      "X-CSRF-TOKEN": proof.data.requestToken, "If-Match": '"' + item.applicationId + "." + item.revision + '"'
    } }, body: { confirmed: true }
  });
  if (response.status === 401) return expired;
  if (response.status === 403) return denied;
  if (response.status === 404) return "This application is no longer available for checks.";
  if (response.status === 409) return "An evaluation is in progress. Refresh after it finishes.";
  if (response.status === 412) return "The observation changed. Refresh and review it before confirming again.";
  const now = Date.now();
  return response.status === 200 && data && object(data, ["applicationId", "expiresAt"]) && data.applicationId === item.applicationId &&
    utc(data.expiresAt) > now && utc(data.expiresAt) <= now + 300000 && deadline > now ? null : uncertain;
}
