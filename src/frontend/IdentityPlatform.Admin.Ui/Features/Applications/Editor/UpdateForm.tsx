import { useState } from "react";
import { useFieldErrors } from "./useFieldErrors";
import { editing, registration } from "./english";
import { Button } from "../../../Components/Button";
import { CreateFields } from "./CreateForm";
import { browserProfile, nativeProfile, validateEdit, deviceProfile, emptyDraft, type Draft, type Errors, type EditDraft, type ReplacementDraft, machineProfile, keyedMachineProfile, isKeyedProfile } from "./input";
import type { Details } from "./observation";
/** Separates presentation editing from explicit credential replacement; identity remains immutable. */
export function UpdateForm({ details, action, edit, replace, cancel }: { details: Details; action: "edit" | "replace";
  edit: (draft: EditDraft) => Promise<Errors>; replace: (draft: ReplacementDraft) => Promise<Errors>; cancel: () => void }) {
  const keyed = isKeyedProfile(details.profile);
  const [draft, setDraft] = useState<Draft>({ ...emptyDraft, displayName: details.displayName!, redirectUris: details.redirectUris.join("\n") });
  const [confirmed, setConfirmed] = useState(false);
  const { errors, setErrors, summary, report } = useFieldErrors();
  function correct(next: Draft) {
    if (action === "edit" && Object.keys(errors).length)
      setErrors(validateEdit(next, details.profile, details.postLogoutRedirectUri).errors);
  }
  const nameOnly = details.profile === machineProfile || details.profile === deviceProfile;
  return <form className="application-editor-form" noValidate autoComplete="off" onSubmit={async event => {
    event.preventDefault(); report(await (action === "edit" ? edit({ displayName: draft.displayName, redirectUris: draft.redirectUris })
      : replace({ confirmed, credentialExpiresAt: draft.credentialExpiresAt, ...(keyed ? { kid: draft.kid, modulus: draft.modulus, exponent: draft.exponent } : {}) })));
  }}>
    <p>{editing.identity} <strong className="application-client-id">{details.clientId}</strong></p>
    {action === "edit" && <>
      {nameOnly && <p>{editing.nameOnly}</p>}
      {details.profile === nativeProfile && <p>{editing.native}</p>}
      {details.profile === browserProfile && <p>{editing.browser}</p>}
      {details.postLogoutRedirectUri && <p>{editing.separate} <bdi>{details.postLogoutRedirectUri}</bdi></p>}
    </>}
    <CreateFields onCorrect={correct} machine={details.profile === keyedMachineProfile || details.profile === machineProfile} device={details.profile === deviceProfile} keyed={keyed} draft={draft} errors={errors} setDraft={setDraft} summary={summary} mode={action} />
    {action === "replace" && <div className="editor-notice"><h3>The current {keyed ? "key" : "secret"} will stop working immediately</h3>
      <p>Replacement requires current credential permission and a recent MFA sign-in. {keyed ? "Configure the application to sign fresh assertions with the replacement key." : "Save the replacement secret when shown and update your application’s secret store."}{!keyed && " A lost secret cannot be retrieved. Pending sign-ins must start again."}</p>
      <label className="editor-confirmation" htmlFor="editor-confirmed"><input id="editor-confirmed" type="checkbox" checked={confirmed}
        onChange={event => setConfirmed(event.target.checked)} aria-invalid={!!errors.confirmed} aria-describedby={errors.confirmed ? "editor-confirmed-error" : undefined} required />
        I confirm that the current {keyed ? "key" : "secret"} for {details.clientId} will stop working immediately.</label>
      {errors.confirmed && <p className="field-error" id="editor-confirmed-error">{errors.confirmed}</p>}
    </div>}
    <div className="actions"><Button type="submit">{action === "edit" ? editing.save : keyed ? "Replace public key" : "Replace secret"}</Button><Button type="button" secondary onClick={cancel}>{registration.cancel}</Button></div>
  </form>;
}
