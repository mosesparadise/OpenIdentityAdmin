import createClient from "openapi-fetch";
import type { paths } from "../../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { addressable, type CloneInput, type CreateInput, type DeviceInput, type NativeInput, type BrowserInput, type MachineInput, type KeyRegistration, type WebKeyRegistration, type KeyReplacement, type EditInput, type ReplacementInput, type LifecycleInput } from "./input";
import type { Result } from "./observation";
const collection = "/bff/api/v1/applications";
/** Bounds successful JSON before parsing and discards all remote error bodies, cookies and exception text. */
export async function bounded(request: Request): Promise<Response> {
  const response = await fetch(request);
  if (response.redirected) { await response.body?.cancel(); throw new Error("Application response rejected"); }
  if (![200, 201, 202].includes(response.status)) { await response.body?.cancel(); return new Response(null, { status: response.status }); }
  if (response.headers.get("content-type")?.split(";")[0].trim().toLowerCase() !== "application/json" ||
      !response.headers.get("cache-control")?.split(",").some(value => value.trim().toLowerCase() === "no-store") ||
      response.headers.get("x-content-type-options") !== "nosniff" || !response.body) {
    await response.body?.cancel(); throw new Error("Application response rejected");
  }
  const reader = response.body.getReader(); const parts: Uint8Array[] = []; let size = 0;
  try { for (;;) { const { value, done } = await reader.read(); if (done) break;
    size += value.byteLength; if (size > 524288) throw new Error("Application response too large"); parts.push(value);
  } } finally { await reader.cancel(); reader.releaseLock(); }
  const bytes = new Uint8Array(size); let offset = 0;
  for (const part of parts) { bytes.set(part, offset); offset += part.byteLength; }
  return new Response(bytes, { status: response.status, headers: response.headers });
}
/** Uses generated operations with fixed origin, cookies, bounded cancellation and no redirect, bearer forwarding or retry. */
export function editorClient() {
  const client = createClient<paths>({ baseUrl: window.location.origin, fetch: bounded });
  const options = (signal: AbortSignal) => ({ credentials: "same-origin" as const, cache: "no-store" as const, redirect: "error" as const,
    signal: AbortSignal.any([signal, AbortSignal.timeout(10000)]) });
  const target = (id: string) => {
    if (!addressable(id)) throw new Error("Unsupported application identity");
    return `${window.location.origin}${collection}/${encodeURIComponent(id).replace(/[!'()*]/g, character => `%${character.charCodeAt(0).toString(16).toUpperCase()}`)}`;
  };
  return {
    async token(signal: AbortSignal): Promise<Result> {
      const { data, response } = await client.GET("/bff/api/v1/applications/antiforgery", options(signal));
      return { status: response.status, value: data };
    },
    async details(id: string, signal: AbortSignal): Promise<Result> {
      const path = target(id);
      const { data, response } = await client.GET("/bff/api/v1/applications/{id}", { ...options(signal), params: { path: { id } }, pathSerializer: () => path });
      return { status: response.status, value: data, etag: response.headers.get("etag") };
    },
    async scopes(id: string, signal: AbortSignal): Promise<Result> {
      const path = target(id) + "/scopes";
      const { data, response } = await client.GET("/bff/api/v1/applications/{id}/scopes", { ...options(signal), params: { path: { id } }, pathSerializer: () => path });
      return { status: response.status, value: data, etag: response.headers.get("etag") };
    },
    async clone(id: string, version: string, input: CloneInput, token: string, signal: AbortSignal): Promise<Result> {
      const path = target(id) + "/clone";
      const { data, response } = await client.POST("/bff/api/v1/applications/{id}/clone", { ...options(signal),
        params: { path: { id }, header: { "If-Match": version, "X-CSRF-TOKEN": token } }, pathSerializer: () => path, body: input });
      return { status: response.status, value: data, etag: response.headers.get("etag") };
    },
    async edit(id: string, version: string, input: EditInput, token: string, signal: AbortSignal): Promise<Result> {
      const path = target(id);
      const { data, response } = await client.PUT("/bff/api/v1/applications/{id}", { ...options(signal),
        params: { path: { id }, header: { "If-Match": version, "X-CSRF-TOKEN": token } }, pathSerializer: () => path, body: input });
      return { status: response.status, value: data, etag: response.headers.get("etag") };
    },
    async replace(id: string, version: string, input: ReplacementInput, token: string, signal: AbortSignal): Promise<Result> {
      const path = target(id) + "/secret-replacements";
      const { data, response } = await client.POST("/bff/api/v1/applications/{id}/secret-replacements", { ...options(signal),
        params: { path: { id }, header: { "If-Match": version, "X-CSRF-TOKEN": token } }, pathSerializer: () => path, body: input });
      return { status: response.status, value: data, etag: response.headers.get("etag") };
    },
    async retire(id: string, version: string, key: string, input: LifecycleInput, token: string, signal: AbortSignal): Promise<Result> {
      const path = target(id) + "/retirement";
      const { data, response } = await client.POST("/bff/api/v1/applications/{id}/retirement", { ...options(signal),
        params: { path: { id }, header: { "If-Match": version, "Idempotency-Key": key, "X-CSRF-TOKEN": token } }, pathSerializer: () => path, body: input });
      return { status: response.status, value: data, etag: response.headers.get("etag"), location: response.headers.get("location") };
    },
    async lifecycle(id: string, version: string, input: LifecycleInput, enabled: boolean, token: string, signal: AbortSignal): Promise<Result> {
      const route = enabled ? "/bff/api/v1/applications/{id}/enable" : "/bff/api/v1/applications/{id}/disable";
      const path = target(id) + (enabled ? "/enable" : "/disable");
      const { data, response } = await client.POST(route, { ...options(signal),
        params: { path: { id }, header: { "If-Match": version, "X-CSRF-TOKEN": token } }, pathSerializer: () => path, body: input });
      return { status: response.status, value: data, etag: response.headers.get("etag") };
    },
    async createMachineKey(input: KeyRegistration, token: string, signal: AbortSignal): Promise<Result> {
      const { data, response } = await client.POST("/bff/api/v1/applications/machine-key-registrations", { ...options(signal),
        params: { header: { "X-CSRF-TOKEN": token } }, body: input });
      return { status: response.status, value: data, etag: response.headers.get("etag") };
    },
    async createWebKey(input: WebKeyRegistration, token: string, signal: AbortSignal): Promise<Result> {
      const { data, response } = await client.POST("/bff/api/v1/applications/web-key-registrations", { ...options(signal),
        params: { header: { "X-CSRF-TOKEN": token } }, body: input });
      return { status: response.status, value: data, etag: response.headers.get("etag") };
    },
    async replaceKey(id: string, version: string, input: KeyReplacement, token: string, signal: AbortSignal): Promise<Result> {
      const path = target(id) + "/key-replacements";
      const { data, response } = await client.POST("/bff/api/v1/applications/{id}/key-replacements", { ...options(signal),
        params: { path: { id }, header: { "If-Match": version, "X-CSRF-TOKEN": token } }, pathSerializer: () => path, body: input });
      return { status: response.status, value: data, etag: response.headers.get("etag") };
    },
    async createMachine(input: MachineInput, token: string, signal: AbortSignal): Promise<Result> {
      const { data, response } = await client.POST("/bff/api/v1/applications/machine-registrations", { ...options(signal), params: { header: { "X-CSRF-TOKEN": token } }, body: input });
      return { status: response.status, value: data, etag: response.headers.get("etag") };
    },
    async createNative(input: NativeInput, token: string, signal: AbortSignal): Promise<Result> {
      const { data, response } = await client.POST("/bff/api/v1/applications/native-registrations", { ...options(signal), params: { header: { "X-CSRF-TOKEN": token } }, body: input });
      return { status: response.status, value: data, etag: response.headers.get("etag") };
    },
    async createDevice(input: DeviceInput, token: string, signal: AbortSignal): Promise<Result> {
      const { data, response } = await client.POST("/bff/api/v1/applications/device-registrations", { ...options(signal), params: { header: { "X-CSRF-TOKEN": token } }, body: input });
      return { status: response.status, value: data, etag: response.headers.get("etag") };
    },
    async createBrowser(input: BrowserInput, token: string, signal: AbortSignal): Promise<Result> {
      const { data, response } = await client.POST("/bff/api/v1/applications/browser-registrations", { ...options(signal), params: { header: { "X-CSRF-TOKEN": token } }, body: input });
      return { status: response.status, value: data, etag: response.headers.get("etag") };
    },
    async create(input: CreateInput, token: string, signal: AbortSignal): Promise<Result> {
      const { data, response } = await client.POST(collection, { ...options(signal), params: { header: { "X-CSRF-TOKEN": token } }, body: input });
      return { status: response.status, value: data, etag: response.headers.get("etag") };
    }
  };
}
export type EditorClient = ReturnType<typeof editorClient>;
