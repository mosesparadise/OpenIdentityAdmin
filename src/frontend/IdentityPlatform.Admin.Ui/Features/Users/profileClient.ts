import createClient from "openapi-fetch";
import type { paths } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { bounded } from "../Applications/Editor/client";
import { addressableUser, type ProfileInput, type ProfileResult } from "./profile";

const collection = "/bff/api/v1/users";
const profile = "/bff/api/v1/users/{id}";
export function userTarget(id: string): string {
  if (!addressableUser(id)) throw new Error("Unsupported user identity");
  const segment = encodeURIComponent(id).replace(/[!'()*]/g, c => "%" + c.charCodeAt(0).toString(16).toUpperCase());
  return window.location.origin + collection + "/" + segment;
}

/** Generated same-origin requests. Each mutation uses a new antiforgery proof and one explicit dispatch. */
export function profileClient() {
  const client = createClient<paths>({ baseUrl: window.location.origin, fetch: bounded });
  const options = (signal: AbortSignal) => ({
    credentials: "same-origin" as const, cache: "no-store" as const, redirect: "error" as const,
    signal: AbortSignal.any([signal, AbortSignal.timeout(10_000)])
  });
  return {
    async read(id: string, signal: AbortSignal): Promise<ProfileResult> {
      const path = userTarget(id);
      const { data, response } = await client.GET(profile, { ...options(signal), params: { path: { id } }, pathSerializer: () => path });
      return { status: response.status, value: data, etag: response.headers.get("etag") };
    },
    async proof(signal: AbortSignal): Promise<ProfileResult> {
      const { data, response } = await client.GET("/bff/api/v1/users/antiforgery/token", options(signal));
      return { status: response.status, value: data };
    },
    async create(input: ProfileInput, proof: string, signal: AbortSignal): Promise<ProfileResult> {
      const { data, response } = await client.POST(collection, { ...options(signal), params: { header: { "X-CSRF-TOKEN": proof } }, body: input });
      return { status: response.status, value: data, etag: response.headers.get("etag") };
    },
    async update(id: string, etag: string, input: ProfileInput, proof: string, signal: AbortSignal): Promise<ProfileResult> {
      const path = userTarget(id);
      const { data, response } = await client.PUT(profile, { ...options(signal), params: { path: { id }, header: { "X-CSRF-TOKEN": proof, "If-Match": etag } },
        pathSerializer: () => path, body: input });
      return { status: response.status, value: data, etag: response.headers.get("etag") };
    }
  };
}
export type ProfileClient = ReturnType<typeof profileClient>;
