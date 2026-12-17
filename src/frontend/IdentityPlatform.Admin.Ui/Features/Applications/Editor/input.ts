import type { components } from "../../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
export type CloneInput = components["schemas"]["ApplicationClone"];
export type CloneDraft = { confirmed: boolean; clientId: string; displayName: string; credentialExpiresAt: string };
export type CreateInput = components["schemas"]["ApplicationCreate"];
export type RegistrationType = "web" | "par-web" | "native" | "browser" | "device" | "machine" | "keyed-machine" | "keyed-web";
export const deviceProfile = "managed-device-v1";
export type DeviceInput = components["schemas"]["ApplicationDeviceCreate"];
export type MachineInput = components["schemas"]["ApplicationMachineCreate"];
export const keyedMachineProfile = "managed-machine-key-v1";
export const keyedWebProfile = "managed-web-key-v1";
/** Identifies registrations that authenticate with a public key and never receive a shared secret. */
export function isKeyedProfile(profile: unknown): boolean { return profile === keyedMachineProfile || profile === keyedWebProfile; }
export const machineProfile = "managed-machine-v1";
export type PublicKey = components["schemas"]["ApplicationPublicKey"];
export type KeyRegistration = components["schemas"]["ApplicationKeyMachineCreate"];
export type WebKeyRegistration = components["schemas"]["ApplicationKeyWebCreate"];
export type KeyReplacement = components["schemas"]["ApplicationKeyReplacement"];
export type KeyFields = { kid?: string; modulus?: string; exponent?: string };
export type BrowserInput = components["schemas"]["ApplicationBrowserCreate"];
export const browserProfile = "managed-browser-v1";
export const nativeProfile = "managed-native-v1";
export type NativeInput = components["schemas"]["ApplicationNativeCreate"];
export type EditInput = components["schemas"]["ApplicationEdit"];
export type LifecycleDraft = { reason: string; confirm: boolean };
export type LifecycleInput = components["schemas"]["ApplicationLifecycle"];
export type ReplacementInput = components["schemas"]["ApplicationSecretReplacement"];
export type EditDraft = Pick<Draft, "displayName" | "redirectUris">;
export type ReplacementDraft = KeyFields & { confirmed: boolean; credentialExpiresAt: string };
export type Draft = KeyFields & { postLogoutRedirectUri?: string; origins?: string; clientId: string; displayName: string; redirectUris: string; credentialExpiresAt: string };
export type Errors = Partial<Record<keyof Draft | "confirmed" | "reason", string>>;
export const emptyDraft: Draft = { origins: "", clientId: "", displayName: "", redirectUris: "", credentialExpiresAt: "" };
const whitespace = /[\s\u0085]/u;
const controls = /[\u0000-\u001f\u007f-\u009f]/u;

/** Rejects malformed UTF-16 rather than allowing serialization to replace identity characters. */
export function text(value: unknown, maximum: number): value is string {
  if (typeof value !== "string" || !value.trim() || value.length > maximum || controls.test(value)) return false;
  for (let i = 0; i < value.length; i++) {
    const unit = value.charCodeAt(i);
    if (unit >= 0xd800 && unit <= 0xdbff) {
      const next = value.charCodeAt(++i);
      if (!(next >= 0xdc00 && next <= 0xdfff)) return false;
    } else if (unit >= 0xdc00 && unit <= 0xdfff) return false;
  }
  return true;
}
/** Preserves exact canonical HTTPS callbacks, without trimming, implicit encoding or normalization. */
export function callback(value: unknown): value is string {
  if (!text(value, 2048) || whitespace.test(value) || /%(?![\da-f]{2})/i.test(value)) return false;
  try { const uri = new URL(value); return uri.protocol === "https:" && !uri.username && !uri.password && !uri.hash && uri.href === value; }
  catch { return false; }
}
/** Native application links use exact HTTPS DNS names eligible for platform association. */
export function nativeCallback(value: unknown): value is string {
  if (!callback(value)) return false;
  const host = new URL(value).hostname;
  return host.includes(".") && !host.endsWith(".") && !host.endsWith(".localhost") && !/^\d+\.\d+\.\d+\.\d+$/.test(host);
}
/** Accepts an actual UTC instant and rejects calendar/parser aliases. */
export function utc(value: unknown, whole = false): number {
  if (typeof value !== "string" || !(whole ? /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$/ : /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?(?:Z|\+00:00)$/).test(value) || value.startsWith("0000")) return NaN;
  const time = Date.parse(value);
  return Number.isFinite(time) && new Date(time).toISOString().slice(0, 19) === value.slice(0, 19) ? time : NaN;
}
/** Builds only the approved generated input fields; explicit expiry has no inferred duration or timezone conversion. */
export function validate(draft: Draft, now: number): { input?: CreateInput; errors: Errors } {
  const errors: Errors = {};
  if (!text(draft.clientId, 100) || whitespace.test(draft.clientId)) errors.clientId = "Enter 1–100 characters without whitespace or control characters.";
  if (!text(draft.displayName, 200)) errors.displayName = "Enter a name of 1–200 characters without control characters.";
  const redirectUris = draft.redirectUris.split(/\r?\n/);
  if (redirectUris.length > 10 || redirectUris.some(value => !callback(value)) || new Set(redirectUris).size !== redirectUris.length)
    errors.redirectUris = "Enter 1–10 different, exact HTTPS callbacks, one per line, without spaces, credentials or fragments.";
  if (!(utc(draft.credentialExpiresAt, true) > now)) errors.credentialExpiresAt = "Enter a future UTC date and time as YYYY-MM-DDTHH:mm:ssZ.";
  const destination = draft.postLogoutRedirectUri;
  if (destination && (!callback(destination) || /[?#]/u.test(destination) || redirectUris.includes(destination)))
    errors.postLogoutRedirectUri = "Enter a separate HTTPS URL without a query or fragment.";
  const input = { clientId: draft.clientId, displayName: draft.displayName, redirectUris, credentialExpiresAt: draft.credentialExpiresAt,
    ...(destination ? { postLogoutRedirectUri: destination } : {}) };
  if (new TextEncoder().encode(JSON.stringify(input)).length > 32768) errors.redirectUris = "The registration exceeds the 32 KiB request limit.";
  return Object.keys(errors).length ? { errors } : { errors, input };
}
/** Keeps the literal antiforgery endpoint and URL dot segments out of details navigation. */
export function addressable(id: string): boolean { return text(id, 400) && id !== "." && id !== ".." && id.toLowerCase() !== "antiforgery"; }

/** Validates only mutable presentation fields; neither identity nor credential lifecycle can enter PUT input. */
export function validateEdit(draft: EditDraft, profile: string | null = null): { input?: EditInput; errors: Errors } {
  const errors: Errors = {};
  if (!text(draft.displayName, 200)) errors.displayName = "Enter a name of 1–200 characters without control characters.";
  if (profile === deviceProfile) return Object.keys(errors).length ? { errors } : { errors, input: { displayName: draft.displayName, redirectUris: [] } };
  const machine = profile === machineProfile;
  const redirectUris = machine && !draft.redirectUris ? [] : draft.redirectUris.split(/\r?\n/);
  if (redirectUris.length > 10 || redirectUris.some(value => !callback(value)) || new Set(redirectUris).size !== redirectUris.length)
    errors.redirectUris = "Enter 1–10 different, exact HTTPS callbacks, one per line, without spaces, credentials or fragments.";
  if (machine && redirectUris.length) errors.redirectUris = "Machine clients cannot register callback URLs.";
  if (profile === nativeProfile && !redirectUris.every(nativeCallback)) errors.redirectUris = "Use an exact HTTPS callback on a DNS name associated with your native application.";
  const input = { displayName: draft.displayName, redirectUris };
  if (new TextEncoder().encode(JSON.stringify(input)).length > 32768) errors.redirectUris = "The change exceeds the 32 KiB request limit.";
  return Object.keys(errors).length ? { errors } : { errors, input };
}
/** Sends the permanent device ID and the name a user will recognize at consent. */
export function validateDevice(draft: Draft): { input?: DeviceInput; errors: Errors } {
  const { errors } = validateEdit(draft, deviceProfile);
  if (!text(draft.clientId, 100) || whitespace.test(draft.clientId)) errors.clientId = "Enter 1–100 characters without whitespace or control characters.";
  return Object.keys(errors).length ? { errors } : { errors, input: { clientId: draft.clientId, displayName: draft.displayName } };
}
/** Constructs the secretless registration body without an expiry or any credential fields. */
export function validateNative(draft: Draft): { input?: NativeInput; errors: Errors } {
  const { errors, input: edit } = validateEdit(draft, nativeProfile);
  if (!text(draft.clientId, 100) || whitespace.test(draft.clientId)) errors.clientId = "Enter 1–100 characters without whitespace or control characters.";
  if (!edit || Object.keys(errors).length) return { errors };
  const input = { clientId: draft.clientId, ...edit };
  if (new TextEncoder().encode(JSON.stringify(input)).length > 32768) return { errors: { redirectUris: "The registration exceeds the 32 KiB request limit." } };
  return { input, errors };
}
/** Builds service credentials without callbacks, user login or browser origin policy. */
export function validateMachine(draft: Draft, now: number): { input?: MachineInput; errors: Errors } {
  const errors: Errors = {};
  if (!text(draft.clientId, 100) || whitespace.test(draft.clientId)) errors.clientId = "Enter 1–100 characters without whitespace or control characters.";
  if (!text(draft.displayName, 200)) errors.displayName = "Enter a name of 1–200 characters without control characters.";
  if (!(utc(draft.credentialExpiresAt, true) > now)) errors.credentialExpiresAt = "Enter a future UTC date and time as YYYY-MM-DDTHH:mm:ssZ.";
  const input = { clientId: draft.clientId, displayName: draft.displayName, credentialExpiresAt: draft.credentialExpiresAt };
  return Object.keys(errors).length ? { errors } : { input, errors };
}
/** Accepts only public JWK parameters, retaining their exact unpadded unsigned encoding. */
export function validatePublicKey(fields: KeyFields): { key?: PublicKey; errors: Errors } {
  const errors: Errors = {};
  const { kid = "", modulus = "", exponent = "" } = fields;
  if (!/^[\x20-\x7e]{1,128}$/.test(kid)) errors.kid = "Enter a public key ID of 1–128 ASCII characters.";
  const unsigned = (value: string) => {
    if (!/^[A-Za-z0-9_-]{1,8192}$/.test(value)) return null;
    try {
      const bytes = atob(value.replace(/-/g, "+").replace(/_/g, "/"));
      return bytes.charCodeAt(0) !== 0 && btoa(bytes).replace(/=/g, "").replace(/\+/g, "-").replace(/\//g, "_") === value ? bytes : null;
    } catch { return null; }
  };
  const bytes = unsigned(modulus);
  if (!bytes || bytes.length * 8 - Math.clz32(bytes.charCodeAt(0)) + 24 < 3072) errors.modulus = "Enter the public modulus of an RSA key of at least 3072 bits.";
  if (!unsigned(exponent)) errors.exponent = "Enter the unpadded base64url public exponent.";
  return Object.keys(errors).length ? { errors } : { errors, key: { kty: "RSA", kid, alg: "RS256", use: "sig", n: modulus, e: exponent } };
}

/** Matches the canonical Origin header sent by the browser for a credential-free HTTPS fetch. */
export function browserOrigin(value: unknown): value is string {
  if (!text(value, 300) || /[^!-~]|[*%]/.test(value)) return false;
  try { const uri = new URL(value); return uri.protocol === "https:" && uri.origin === value; }
  catch { return false; }
}
/** Builds independent callback and origin sets for a public browser application. */
export function validateBrowser(draft: Draft): { input?: BrowserInput; errors: Errors } {
  const { errors, input: edit } = validateEdit(draft);
  if (!text(draft.clientId, 100) || whitespace.test(draft.clientId)) errors.clientId = "Enter 1–100 characters without whitespace or control characters.";
  const origins = (draft.origins ?? "").split(/\r?\n/);
  if (origins.length > 10 || !origins.every(browserOrigin) || new Set(origins).size !== origins.length)
    errors.origins = "Enter 1–10 distinct HTTPS origins, one per line. Omit the path and trailing slash.";
  if (!edit || Object.keys(errors).length) return { errors };
  const input = { clientId: draft.clientId, ...edit, origins };
  if (new TextEncoder().encode(JSON.stringify(input)).length > 32768) return { errors: { origins: "The registration exceeds the 32 KiB request limit." } };
  return { input, errors };
}
/** Requires a fresh explicit confirmation and expiry, without accepting a previous or caller-selected secret. */
export function validateReplacement(draft: ReplacementDraft, now: number): { input?: ReplacementInput; errors: Errors } {
  const errors: Errors = {};
  if (draft.confirmed !== true) errors.confirmed = "Confirm that the current secret will stop working immediately.";
  if (!(utc(draft.credentialExpiresAt, true) > now)) errors.credentialExpiresAt = "Enter a future UTC date and time as YYYY-MM-DDTHH:mm:ssZ.";
  return Object.keys(errors).length ? { errors } : { errors, input: { confirmed: true, credentialExpiresAt: draft.credentialExpiresAt } };
}

/** Validates new identity and expiry while callbacks remain the exact read-only source configuration. */
export function validateClone(draft: CloneDraft, redirects: readonly string[], now: number): { input?: CloneInput; errors: Errors } {
  const checked = validate({ ...draft, redirectUris: redirects.join("\n") }, now);
  if (!draft.confirmed) checked.errors.confirmed = "Confirm the reviewed configuration and new credential before cloning.";
  if (!checked.input || Object.keys(checked.errors).length) return { errors: checked.errors };
  return { errors: {}, input: { confirmed: true, clientId: draft.clientId, displayName: draft.displayName, credentialExpiresAt: draft.credentialExpiresAt } };
}
