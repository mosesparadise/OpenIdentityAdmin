import { disclosure } from "./english";
import type { Ref } from "react";
import { Button } from "../../../Components/Button";
import { deviceProfile, browserProfile, nativeProfile, machineProfile, keyedMachineProfile, keyedWebProfile, isKeyedProfile, type RegistrationType } from "./input";
import type { Details } from "./observation";
import { detail as text, registrationLabels, flow } from "./detailsText";
import { IntegrationSettings } from "./IntegrationSettings";

type Props = {
  details: Details; secret?: string; dismiss: () => void;
  edit?: () => void; editRef?: Ref<HTMLButtonElement>; replace?: () => void; replaceRef?: Ref<HTMLButtonElement>;
  clone?: () => void; cloneRef?: Ref<HTMLButtonElement>;
  lifecycle?: () => void; lifecycleRef?: Ref<HTMLButtonElement>;
  retire?: () => void; retireRef?: Ref<HTMLButtonElement>;
};

/** The checked web profile has two distinct authorization policies. */
function registration({ profile, requirePar }: Details): RegistrationType | null {
  switch (profile) {
    case "managed-web-v1": return requirePar ? "par-web" : "web";
    case keyedWebProfile: return "keyed-web";
    case nativeProfile: return "native";
    case browserProfile: return "browser";
    case deviceProfile: return "device";
    case machineProfile: return "machine";
    case keyedMachineProfile: return "keyed-machine";
    default: return null;
  }
}

/** Shows checked registration data. Disclosure is kept separate from public integration settings. */
export function DetailsView({ details, secret, dismiss, edit, editRef, replace, replaceRef, clone, cloneRef, lifecycle, lifecycleRef, retire, retireRef }: Props) {
  const profile = registration(details);
  const keyed = isKeyedProfile(details.profile);
  const machine = profile === "machine" || profile === "keyed-machine";
  const publicClient = profile === "native" || profile === "browser" || profile === "device";
  return <>
    {secret !== undefined && <section className="editor-secret" aria-labelledby="secret-heading">
      <h3 id="secret-heading">{disclosure.title}</h3>
      <p id="secret-warning">{disclosure.warning}</p>
      <label htmlFor="created-client-secret">{disclosure.label}</label>
      <textarea id="created-client-secret" value={secret} readOnly rows={2} spellCheck={false}
        autoComplete="off" aria-describedby="secret-warning secret-help" />
      <p id="secret-help">{disclosure.copy}</p>
      <Button type="button" secondary aria-describedby="secret-help" onClick={dismiss}>{disclosure.hide}</Button>
    </section>}
    <Metadata details={details} profile={profile} machine={machine} />
    {details.editable && profile && <IntegrationSettings profile={profile} clientId={details.clientId}
      enabled={details.enabled} redirectUris={details.redirectUris} />}
    {details.retirement && <p>{text.retiredAt} <time dateTime={details.retirement.retiredAt}>{details.retirement.retiredAt}</time>. {text.retained}</p>}
    <p className="editor-help">{details.retired ? text.history : details.editable ? text.immutable : text.unmanaged}</p>
    {details.editable && profile && <div className="actions">
      {profile !== "keyed-machine" && <Button ref={editRef} onClick={edit}>{text.edit}</Button>}
      {!publicClient && <Button secondary ref={replaceRef} onClick={replace}>{keyed ? text.replaceKey : text.replaceSecret}</Button>}
      {!publicClient && !machine && !keyed && <Button secondary ref={cloneRef} onClick={clone}>{text.clone}</Button>}
      <Button secondary ref={lifecycleRef} onClick={lifecycle}>{details.enabled ? text.disable : text.enable}</Button>
      <Button secondary ref={retireRef} onClick={retire}>{text.retire}</Button>
    </div>}
  </>;
}

/** Callback and origin strings remain inert, including in permanently retired records. */
function Metadata({ details, profile, machine }: { details: Details; profile: RegistrationType | null; machine: boolean }) {
  const { credential, editable, retired } = details;
  const keyed = isKeyedProfile(details.profile);
  const registrationName = retired ? text.retiredRegistration : editable && profile ? registrationLabels[profile] : text.readOnly;
  return <dl className="application-detail-grid">
    <div><dt>{text.name}</dt><dd>{details.displayName || text.unnamed}</dd></div>
    <div><dt>{text.client}</dt><dd className="application-client-id">{details.clientId}</dd></div>
    <div><dt>{text.registration}</dt><dd>{registrationName}</dd></div>
    {(editable || retired) && profile && <>
      <div><dt>{text.status}</dt><dd>{retired ? text.retired : details.enabled ? text.enabled : text.disabled}</dd></div>
      <div><dt>{text.profile}</dt><dd>{flow[profile]}</dd></div>
      {!machine && <div><dt>{text.authentication}</dt><dd>{text.policy}</dd></div>}
    </>}
    {details.postLogoutRedirectUri && <div><dt>{text.signOut}</dt><dd>{details.postLogoutRedirectUri}</dd></div>}
    {!machine && profile !== "device" && <div><dt>{text.callbacks}</dt>
      <dd>{details.redirectUris.length ? <ul>{details.redirectUris.map(uri => <li key={uri}>{uri}</li>)}</ul> : text.hidden}</dd></div>}
    {profile === "browser" && <div><dt>{text.origins}</dt><dd><ul>{details.origins?.map(origin => <li key={origin}>{origin}</li>)}</ul></dd></div>}
    {credential && <>
      <div><dt>{keyed ? text.registered : text.issued}</dt><dd><time dateTime={credential.issuedAt}>{credential.issuedAt}</time></dd></div>
      <div><dt>{keyed ? text.keyExpiry : text.secretExpiry}</dt>
        <dd><time dateTime={credential.expiresAt}>{credential.expiresAt}</time>{Date.parse(credential.expiresAt) <= Date.now() && text.expired}</dd></div>
    </>}
  </dl>;
}
