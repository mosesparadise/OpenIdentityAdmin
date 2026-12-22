import { validation } from "./validationText";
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
  if (!text(draft.clientId, 100) || whitespace.test(draft.clientId)) errors.clientId = validation.clientId;
  if (!text(draft.displayName, 200)) errors.displayName = validation.displayName;
  const redirectUris = draft.redirectUris.split(/\r?\n/);
  if (redirectUris.length > 10 || redirectUris.some(value => !callback(value)) || new Set(redirectUris).size !== redirectUris.length)
    errors.redirectUris = validation.callbacks;
  if (!(utc(draft.credentialExpiresAt, true) > now)) errors.credentialExpiresAt = validation.expiry;
  const destination = draft.postLogoutRedirectUri;
  if (destination && (!callback(destination) || /[?#]/u.test(destination) || redirectUris.includes(destination)))
    errors.postLogoutRedirectUri = validation.signOut;
  const input = { clientId: draft.clientId, displayName: draft.displayName, redirectUris, credentialExpiresAt: draft.credentialExpiresAt,
    ...(destination ? { postLogoutRedirectUri: destination } : {}) };
  if (new TextEncoder().encode(JSON.stringify(input)).length > 32768) errors.redirectUris = validation.registrationSize;
  return Object.keys(errors).length ? { errors } : { errors, input };
}
/** Keeps the literal antiforgery endpoint and URL dot segments out of details navigation. */
export function addressable(id: string): boolean { return text(id, 400) && id !== "." && id !== ".." && id.toLowerCase() !== "antiforgery"; }

/** Validates only mutable presentation fields; neither identity nor credential lifecycle can enter PUT input. */
export function validateEdit(draft: EditDraft, profile: string | null = null, signOut?: string | null): { input?: EditInput; errors: Errors } {
  const errors: Errors = {};
  if (!text(draft.displayName, 200)) errors.displayName = validation.displayName;
  if (profile === deviceProfile) return Object.keys(errors).length ? { errors } : { errors, input: { displayName: draft.displayName, redirectUris: [] } };
  const machine = profile === machineProfile;
  const redirectUris = machine && !draft.redirectUris ? [] : draft.redirectUris.split(/\r?\n/);
  if (redirectUris.length > 10 || redirectUris.some(value => !callback(value)) || new Set(redirectUris).size !== redirectUris.length)
    errors.redirectUris = validation.callbacks;
  if (machine && redirectUris.length) errors.redirectUris = validation.machineCallbacks;
  if (profile === nativeProfile && !redirectUris.every(nativeCallback)) errors.redirectUris = validation.nativeCallbacks;
  if (signOut && redirectUris.includes(signOut)) errors.redirectUris = validation.signOutCollision;
  const input = { displayName: draft.displayName, redirectUris };
  if (new TextEncoder().encode(JSON.stringify(input)).length > 32768) errors.redirectUris = validation.editSize;
  return Object.keys(errors).length ? { errors } : { errors, input };
}
/** Sends the permanent device ID and the name a user will recognize at consent. */
export function validateDevice(draft: Draft): { input?: DeviceInput; errors: Errors } {
  const { errors } = validateEdit(draft, deviceProfile);
  if (!text(draft.clientId, 100) || whitespace.test(draft.clientId)) errors.clientId = validation.clientId;
  return Object.keys(errors).length ? { errors } : { errors, input: { clientId: draft.clientId, displayName: draft.displayName } };
}
/** Constructs the secretless registration body without an expiry or any credential fields. */
export function validateNative(draft: Draft): { input?: NativeInput; errors: Errors } {
  const { errors, input: edit } = validateEdit(draft, nativeProfile);
  if (!text(draft.clientId, 100) || whitespace.test(draft.clientId)) errors.clientId = validation.clientId;
  if (!edit || Object.keys(errors).length) return { errors };
  const input = { clientId: draft.clientId, ...edit };
  if (new TextEncoder().encode(JSON.stringify(input)).length > 32768) return { errors: { redirectUris: validation.registrationSize } };
  return { input, errors };
}
/** Builds service credentials without callbacks, user login or browser origin policy. */
export function validateMachine(draft: Draft, now: number): { input?: MachineInput; errors: Errors } {
  const errors: Errors = {};
  if (!text(draft.clientId, 100) || whitespace.test(draft.clientId)) errors.clientId = validation.clientId;
  if (!text(draft.displayName, 200)) errors.displayName = validation.displayName;
  if (!(utc(draft.credentialExpiresAt, true) > now)) errors.credentialExpiresAt = validation.expiry;
  const input = { clientId: draft.clientId, displayName: draft.displayName, credentialExpiresAt: draft.credentialExpiresAt };
  return Object.keys(errors).length ? { errors } : { input, errors };
}
/** Accepts only public JWK parameters, retaining their exact unpadded unsigned encoding. */
export function validatePublicKey(fields: KeyFields): { key?: PublicKey; errors: Errors } {
  const errors: Errors = {};
  const { kid = "", modulus = "", exponent = "" } = fields;
  if (!/^[\x20-\x7e]{1,128}$/.test(kid)) errors.kid = validation.kid;
  const unsigned = (value: string) => {
    if (!/^[A-Za-z0-9_-]{1,8192}$/.test(value)) return null;
    try {
      const bytes = atob(value.replace(/-/g, "+").replace(/_/g, "/"));
      return bytes.charCodeAt(0) !== 0 && btoa(bytes).replace(/=/g, "").replace(/\+/g, "-").replace(/\//g, "_") === value ? bytes : null;
    } catch { return null; }
  };
  const bytes = unsigned(modulus);
  if (!bytes || bytes.length * 8 - Math.clz32(bytes.charCodeAt(0)) + 24 < 3072) errors.modulus = validation.modulus;
  if (!unsigned(exponent)) errors.exponent = validation.exponent;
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
  if (!text(draft.clientId, 100) || whitespace.test(draft.clientId)) errors.clientId = validation.clientId;
  const origins = (draft.origins ?? "").split(/\r?\n/);
  if (origins.length > 10 || !origins.every(browserOrigin) || new Set(origins).size !== origins.length)
    errors.origins = validation.origins;
  if (!edit || Object.keys(errors).length) return { errors };
  const input = { clientId: draft.clientId, ...edit, origins };
  if (new TextEncoder().encode(JSON.stringify(input)).length > 32768) return { errors: { origins: validation.registrationSize } };
  return { input, errors };
}
/** Requires a fresh explicit confirmation and expiry, without accepting a previous or caller-selected secret. */
export function validateReplacement(draft: ReplacementDraft, now: number, keyed = false): {
  input?: ReplacementInput; key?: PublicKey; errors: Errors;
} {
  const errors: Errors = {};
  if (draft.confirmed !== true) {
    if (keyed) errors.confirmed = validation.keyReplacement;
    else errors.confirmed = validation.replacement;
  }
  if (!(utc(draft.credentialExpiresAt, true) > now)) errors.credentialExpiresAt = validation.expiry;
  const result = keyed ? validatePublicKey(draft) : undefined;
  if (Object.keys(errors).length || result && !result.key) return { errors: { ...errors, ...result?.errors } };
  const input = { confirmed: true, credentialExpiresAt: draft.credentialExpiresAt };
  return result ? { input, errors, key: result.key } : { input, errors };
}

/** Validates new identity and expiry while callbacks remain the exact read-only source configuration. */
export function validateClone(draft: CloneDraft, source: { clientId: string; redirectUris: readonly string[] }, now: number): { input?: CloneInput; errors: Errors } {
  const checked = validate({ ...draft, redirectUris: source.redirectUris.join("\n") }, now);
  if (draft.clientId === source.clientId) checked.errors.clientId = validation.cloneIdentity;
  if (draft.confirmed !== true) checked.errors.confirmed = validation.clone;
  if (!checked.input || Object.keys(checked.errors).length) return { errors: checked.errors };
  return { errors: {}, input: { confirmed: true, clientId: draft.clientId, displayName: draft.displayName, credentialExpiresAt: draft.credentialExpiresAt } };
}

/** Use the same local rules for correction and submission, including errors that depend on two fields. */
export function checkRegistration(draft: Draft, profile: RegistrationType, now: number) {
  const keyed = profile === "keyed-machine" || profile === "keyed-web";
  const publicKey = keyed ? validatePublicKey(draft) : undefined;
  const checked = profile === "keyed-machine" || profile === "machine" ? validateMachine(draft, now)
    : profile === "device" ? validateDevice(draft)
    : profile === "browser" ? validateBrowser(draft)
    : profile === "native" ? validateNative(draft)
    : validate(draft, now);
  return { keyed, publicKey, checked, errors: { ...checked.errors, ...publicKey?.errors } };
}

/** Collect both errors without widening the fixed reasons or accepting truthy confirmation values. */
export function validateLifecycle({ reason, confirm }: LifecycleDraft, retire = false): { input?: LifecycleInput; errors: Errors } {
  const errors: Errors = {};
  if (confirm !== true) {
    if (retire) errors.confirmed = validation.retirement;
    else errors.confirmed = validation.lifecycle;
  }
  if (reason === "maintenance" || reason === "security" || reason === "configuration") {
    return confirm === true ? { input: { reason, confirm }, errors } : { errors };
  }
  errors.reason = validation.reason;
  return { errors };
}
