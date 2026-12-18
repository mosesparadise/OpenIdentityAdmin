import type { Ref } from "react";
import { Button } from "../../../Components/Button";
import { deviceProfile, browserProfile, nativeProfile, machineProfile, keyedMachineProfile, keyedWebProfile, isKeyedProfile } from "./input";
import type { Details } from "./observation";
/** Shows only checked registration metadata; callbacks remain inert text rather than external navigation. */
export function DetailsView({ details, secret, dismiss, edit, replace, clone, cloneRef, lifecycle, lifecycleRef, retire, retireRef }: { details: Details; retire?: () => void; retireRef?: Ref<HTMLButtonElement>; secret?: string; dismiss: () => void; edit?: () => void; replace?: () => void; clone?: () => void; cloneRef?: Ref<HTMLButtonElement>; lifecycle?: () => void; lifecycleRef?: Ref<HTMLButtonElement> }) {
  const native = details.profile === nativeProfile;
  const keyed = isKeyedProfile(details.profile);
  const machine = details.profile === machineProfile || details.profile === keyedMachineProfile;
  const browser = details.profile === browserProfile;
  const device = details.profile === deviceProfile;
  const publicClient = native || browser || device;
  return <>
    {secret !== undefined && <section className="editor-secret" aria-labelledby="secret-heading"><h3 id="secret-heading">Save your client secret now</h3>
      <p>Store it in your application’s secret store. This is the only time it is shown. Switching tabs, hiding this page or session expiry clears this view.</p>
      <label htmlFor="created-client-secret">Client secret</label><textarea id="created-client-secret" value={secret} readOnly rows={2} spellCheck={false} autoComplete="off" aria-describedby="secret-help" />
      <p id="secret-help">Select and copy the value using your browser. Copies you make elsewhere are not removed when you hide it here.</p>
      <Button type="button" secondary onClick={dismiss}>I’ve saved it — hide secret</Button></section>}
    <dl className="application-detail-grid"><div><dt>Display name</dt><dd>{details.displayName || "Unnamed application"}</dd></div>
      <div><dt>Client ID</dt><dd className="application-client-id">{details.clientId}</dd></div>
      <div><dt>Registration</dt><dd>{details.retired ? "Permanently retired managed application" : details.profile === keyedWebProfile ? "Managed confidential web application with a public key" : device ? "Managed public device application" : machine ? "Managed machine client" : browser ? "Managed public browser application" : native ? "Managed public native application" : details.editable ? "Managed confidential web application" : "Read-only registration"}</dd></div>
      {(details.editable || details.retired) && <><div><dt>Application status</dt><dd>{details.retired ? "Permanently retired" : details.enabled ? "Enabled" : "Disabled"}</dd></div><div><dt>Sign-in profile</dt><dd>{device ? "Device authorization with an issuer verification code and explicit consent." : machine ? "Client credentials for assigned API scopes." : <>Authorization code with PKCE S256{browser ? " and registered browser origins" : native ? " and an OS-associated HTTPS callback" : keyed ? " and signed client assertions" : " and a shared client secret"}. OpenID sign-in with assigned scopes.{details.requirePar && " Pushed authorization requests (PAR) are required."}</>}</dd></div>
        {!machine && <div><dt>User authentication</dt><dd>A fresh password and MFA are required. Explicit consent is the default. No administrator permissions are granted to this client.</dd></div>}</>}
      {details.postLogoutRedirectUri && <div><dt>Sign-out return URL</dt><dd>{details.postLogoutRedirectUri}</dd></div>}
      {!machine && !device && <div><dt>HTTPS callbacks</dt><dd>{details.redirectUris.length ? <ul>{details.redirectUris.map(uri => <li key={uri}>{uri}</li>)}</ul> : "Not exposed for this read-only registration."}</dd></div>}
      {browser && <div><dt>Allowed browser origins</dt><dd><ul>{details.origins?.map(origin => <li key={origin}>{origin}</li>)}</ul></dd></div>}
      {details.credential && <><div><dt>{keyed ? "Key registered" : "Secret issued"} (UTC)</dt><dd><time dateTime={details.credential.issuedAt}>{details.credential.issuedAt}</time></dd></div>
        <div><dt>{keyed ? "Key" : "Secret"} expires (UTC)</dt><dd><time dateTime={details.credential.expiresAt}>{details.credential.expiresAt}</time>{Date.parse(details.credential.expiresAt) <= Date.now() && " — expired"}</dd></div></>}
    </dl>
    {details.editable && <details className="editor-help"><summary>Client integration settings</summary>
      {device ? <>
        <p>Use issuer discovery to find the device authorization and token endpoints. Display the verification URI and user code returned for the device.</p>
        <pre className="integration-example">{JSON.stringify({ client_id: details.clientId, grant_type: "urn:ietf:params:oauth:grant-type:device_code", token_endpoint_auth_method: "none", scope: "openid" }, null, 2)}</pre>
        <p>Wait the advertised interval between token requests. On slow_down, add five seconds to the interval. Stop when the user refuses or the code expires.</p>
      </> : machine ? <><p>Assign an API scope to this service. Send the assigned scope in the token request and request scopes for one API audience at a time.</p>
      <pre className="integration-example">{JSON.stringify({ client_id: details.clientId, grant_type: "client_credentials",
        ...(keyed ? { token_endpoint_auth_method: "private_key_jwt", token_endpoint_auth_signing_alg: "RS256" } :
          { token_endpoint_auth_method: "client_secret_basic", client_secret: "<read from your server-side secret store>" }) }, null, 2)}</pre></> : <><p>Use your deployment’s issuer address for discovery. Configure the {browser ? "browser" : native ? "native" : "server-side"} OIDC client with
        the following settings and choose one registered callback for each sign-in.</p>
      <pre className="integration-example">{JSON.stringify({
        client_id: details.clientId,
        redirect_uris: details.redirectUris,
        response_types: ["code"],
        token_endpoint_auth_method: publicClient ? "none" : keyed ? "private_key_jwt" : "client_secret_basic",
        code_challenge_method: "S256",
        scope: "openid",
        ...(keyed ? { token_endpoint_auth_signing_alg: "RS256" } : publicClient ? {} : { client_secret: "<read from your server-side secret store>" })
      }, null, 2)}</pre>
      <p>Generate a fresh PKCE verifier and challenge for each request. Request additional scopes only
        after assignment to this application.</p></>}
      {browser && <p>Make cross-origin requests from one of the allowed browser origins shown above and omit cookies.</p>}
      {keyed && <p>Keep the private RSA key on the server. Use the registered key ID and a fresh assertion identifier (jti) for each token request.</p>}
    </details>}
    {details.retirement && <p>Retired at <time dateTime={details.retirement.retiredAt}>{details.retirement.retiredAt}</time>. History and the client ID are retained. This application cannot be re-enabled. Tokens validated offline may remain valid until expiry, and sessions in other applications may continue.</p>}
    <p className="editor-help">{details.retired ? "Retained details support auditing and grant-revocation recovery." : details.editable ? "Client ID cannot be changed. Details never return a previously issued secret." : "System-owned and unmanaged registrations cannot be changed through this editor."}</p>
    {details.editable && <div className="actions">{details.profile !== keyedMachineProfile && <Button onClick={edit}>Edit application</Button>}{!publicClient && <><Button secondary onClick={replace}>{keyed ? "Replace public key" : "Replace secret"}</Button>{!machine && !keyed && <Button secondary ref={cloneRef} onClick={clone}>Clone application</Button>}</>}<Button secondary ref={lifecycleRef} onClick={lifecycle}>{details.enabled ? "Disable application" : "Re-enable application"}</Button><Button secondary ref={retireRef} onClick={retire}>Retire application</Button></div>}
  </>;
}
