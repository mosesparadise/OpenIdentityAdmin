import type { components } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { object, type Result } from "../Collection/observation";
import { validText } from "./observation";
import { utc } from "../Applications/Editor/input";

export type ProfileInput = components["schemas"]["UserProfileInput"];
export type ProfileResult = Result & { etag?: string | null };
export type Profile = ProfileInput & { id: string; enabled: boolean; expires: number; etag: string };
export type Draft = { userName: string; email: string };
export type FieldErrors = Partial<Record<keyof Draft, string>>;

/** An opaque Identity key must fit one canonical path segment. */
export function addressableUser(id: unknown): id is string {
  return validText(id, 450) && id !== "." && id !== ".." && !/[\\/]/u.test(id);
}

/** Feedback for editable fields. Existing names outside the writer's alphabet stay visible for correction. */
export function validateProfile(draft: Draft): FieldErrors {
  const errors: FieldErrors = {};
  if (!validText(draft.userName, 256) || /[^A-Za-z0-9._@+\-]/u.test(draft.userName))
    errors.userName = "Use 1–256 letters (A–Z), numbers, dots, underscores, hyphens, plus signs or @ signs.";
  if (draft.email !== "" && (!validText(draft.email, 256) || /[\s<>]/u.test(draft.email) || !/^.+@[^@]+$/u.test(draft.email)))
    errors.email = "Enter one email address of up to 256 characters, or leave it blank.";
  return errors;
}

/** Retains only the original short-lived account fields and a strong opaque concurrency token. */
export function observeProfile(result: ProfileResult, id: string | null, now: number): Profile | null {
  const dto = result.value;
  if (!object(dto, ["id", "userName", "email", "enabled", "expiresAt"]) || !addressableUser(dto.id) ||
      (id !== null && dto.id !== id) || !validText(dto.userName, 256) ||
      !(dto.email === null || validText(dto.email, 256)) || typeof dto.enabled !== "boolean" ||
      !result.etag || !/^"[a-f0-9]{64}"$/u.test(result.etag)) return null;
  const expires = utc(dto.expiresAt);
  if (!(expires > now && expires <= now + 300_000)) return null;
  return { id: dto.id, userName: dto.userName, email: dto.email, enabled: dto.enabled, expires, etag: result.etag };
}
