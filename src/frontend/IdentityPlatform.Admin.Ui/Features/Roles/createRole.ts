import createClient from "openapi-fetch";
import type { paths } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { bounded } from "../Applications/Editor/client";
import { utc } from "../Applications/Editor/input";
import { object, validText } from "../Collection/observation";

export const unknownOutcome = "Creation could not be confirmed. Check the role directory before submitting again.";
const unavailable = "The role service is unavailable. Open the form again to retry.";
const expired = "Your session has expired. Sign in again to create a role.";

function failure(status: number, sent: boolean) {
  switch (status) {
    case 400: return "The request was rejected. Check the role name and open the form again.";
    case 401: return sent ? "Your session has expired. Check the role directory after signing in before submitting again." : expired;
    case 403: return "Creating roles requires role-management permission and recent MFA.";
    case 409: return "The name is already in use or the role catalogue is full.";
    default: return sent ? unknownOutcome : unavailable;
  }
}

/** Obtains a role-specific proof and submits exactly once within the original session. */
export async function createRole(name: string, expires: number, signal: AbortSignal, onSend: () => void): Promise<string | null> {
  const client = createClient<paths>({ baseUrl: window.location.origin, fetch: bounded });
  const options = { credentials: "same-origin", cache: "no-store", redirect: "error",
    signal: AbortSignal.any([signal, AbortSignal.timeout(10_000)]) } as const;
  let sent = false;
  try {
    if (options.signal.aborted || Date.now() >= expires) return expired;
    const proof = await client.GET("/bff/api/v1/roles/antiforgery/token", options);
    if (options.signal.aborted || Date.now() >= expires) return expired;
    if (proof.response.status !== 200) return failure(proof.response.status, false);
    if (!object(proof.data, ["requestToken"]) || typeof proof.data.requestToken !== "string" ||
        !/^[A-Za-z0-9_-]{1,4096}$/u.test(proof.data.requestToken)) return unavailable;
    sent = true;
    onSend();
    const result = await client.POST("/bff/api/v1/roles", { ...options,
      params: { header: { "X-CSRF-TOKEN": proof.data.requestToken } }, body: { name } });
    if (result.response.status !== 201) return failure(result.response.status, true);
    const receipt = result.data;
    const now = Date.now();
    if (options.signal.aborted || now >= expires || !object(receipt, ["id", "name", "expiresAt"]) ||
        !validText(receipt.id, 450) || receipt.name !== name) return unknownOutcome;
    const deadline = utc(receipt.expiresAt);
    return deadline > now && deadline <= now + 300_000 ? null : unknownOutcome;
  } catch { return sent ? unknownOutcome : unavailable; }
}
