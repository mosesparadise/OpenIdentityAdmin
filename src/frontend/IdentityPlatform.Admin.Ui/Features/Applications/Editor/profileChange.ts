import type { Draft, RegistrationType } from "./input";
import { resetText } from "./english";

/** Carry forward only identity fields and compatible callbacks. Never place draft values in the status text. */
export function changeProfile(previous: Draft, next: RegistrationType) {
  const callbacks = next !== "device" && next !== "machine" && next !== "keyed-machine";
  const draft: Draft = {
    clientId: previous.clientId,
    displayName: previous.displayName,
    redirectUris: callbacks ? previous.redirectUris : "",
    postLogoutRedirectUri: "",
    credentialExpiresAt: "",
    origins: "",
    kid: "",
    modulus: "",
    exponent: ""
  };
  const cleared: string[] = [];
  if (!callbacks && previous.redirectUris) cleared.push(resetText.callbacks);
  if (previous.postLogoutRedirectUri) cleared.push(resetText.signOut);
  if (previous.credentialExpiresAt) cleared.push(resetText.expiry);
  if (previous.origins) cleared.push(resetText.origins);
  if (previous.kid || previous.modulus || previous.exponent) cleared.push(resetText.publicKey);
  return { draft, notice: cleared.length ? resetText.describe(cleared) : "" };
}
