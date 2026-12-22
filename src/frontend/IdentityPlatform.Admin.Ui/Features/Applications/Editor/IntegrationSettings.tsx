import type { RegistrationType } from "./input";
import { integration as text } from "./detailsText";
import type { Details } from "./observation";

type Settings = Pick<Details, "clientId" | "redirectUris" | "enabled"> & { profile: RegistrationType };

/** Construct a client configuration from public fields only. */
function example({ clientId, redirectUris, profile }: Settings) {
  const client_id = clientId;
  if (profile === "device") return {
    client_id, grant_type: "urn:ietf:params:oauth:grant-type:device_code", token_endpoint_auth_method: "none", scope: "openid"
  };
  const authentication = profile === "browser" || profile === "native" ? { token_endpoint_auth_method: "none" }
    : profile === "keyed-web" || profile === "keyed-machine"
      ? { token_endpoint_auth_method: "private_key_jwt", token_endpoint_auth_signing_alg: "RS256" }
      : { token_endpoint_auth_method: "client_secret_basic", client_secret: text.placeholder };
  if (profile === "machine" || profile === "keyed-machine") return { client_id, grant_type: "client_credentials", ...authentication };
  return {
    client_id, redirect_uris: redirectUris, response_types: ["code"], ...authentication, code_challenge_method: "S256", scope: "openid"
  };
}

/** Native disclosure keeps the example inert and keyboard operable. */
export function IntegrationSettings(settings: Settings) {
  const { profile } = settings;
  const device = profile === "device";
  const machine = profile === "machine" || profile === "keyed-machine";
  const client = profile === "native" || profile === "browser" ? profile : "server-side";
  return <details className="editor-help">
    <summary>{text.title}</summary>
    {!settings.enabled && <p>{text.disabled}</p>}
    <p>{device ? text.device : machine ? text.machine : text.discovery(client)}</p>
    <pre className="integration-example">{JSON.stringify(example(settings), null, 2)}</pre>
    {device && <p>{text.poll}</p>}
    {!device && !machine && <p>{text.pkce}</p>}
    {profile === "par-web" && <><p>{text.push}</p><p>{text.redirect}</p></>}
    {profile === "browser" && <p>{text.origins}</p>}
    {(profile === "keyed-machine" || profile === "keyed-web") && <p>{text.assertion}</p>}
  </details>;
}
