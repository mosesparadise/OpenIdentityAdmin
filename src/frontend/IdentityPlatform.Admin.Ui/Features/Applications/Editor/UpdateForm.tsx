import { useState } from "react";
import { useFieldErrors } from "../../../Components/useFieldErrors";
import { detail } from "./detailsText";
import { editing, registration, replacement } from "./english";
import { Button } from "../../../Components/Button";
import { CreateFields } from "./CreateForm";
import { browserProfile, nativeProfile, validateReplacement, validateEdit, deviceProfile, emptyDraft, type Draft, type Errors, type EditDraft, type ReplacementDraft, machineProfile, keyedMachineProfile, isKeyedProfile } from "./input";
import type { Details } from "./observation";
/** Separates presentation editing from explicit credential replacement; identity remains immutable. */
export function UpdateForm({ details, action, edit, replace, cancel }: { details: Details; action: "edit" | "replace";
  edit: (draft: EditDraft) => Promise<Errors>; replace: (draft: ReplacementDraft) => Promise<Errors>; cancel: () => void }) {
  const keyed = isKeyedProfile(details.profile);
  const [draft, setDraft] = useState<Draft>({ ...emptyDraft, displayName: details.displayName!, redirectUris: details.redirectUris.join("\n") });
  const [confirmed, setConfirmed] = useState(false);
  const { errors, setErrors, summary, report } = useFieldErrors<keyof Errors>();
  function replacementDraft(next: Draft, accepted: boolean): ReplacementDraft {
    return { confirmed: accepted, credentialExpiresAt: next.credentialExpiresAt,
      ...(keyed ? { kid: next.kid, modulus: next.modulus, exponent: next.exponent } : {}) };
  }
  function correct(next: Draft, accepted = confirmed) {
    if (!Object.keys(errors).length) return;
    setErrors(action === "edit" ? validateEdit(next, details.profile, details.postLogoutRedirectUri).errors
      : validateReplacement(replacementDraft(next, accepted), Date.now(), keyed).errors);
  }
  const nameOnly = details.profile === machineProfile || details.profile === deviceProfile;
  return <form className="application-editor-form" noValidate autoComplete="off" onSubmit={async event => {
    event.preventDefault(); report(await (action === "edit" ? edit({ displayName: draft.displayName, redirectUris: draft.redirectUris })
      : replace(replacementDraft(draft, confirmed))));
  }}>
    <p>{editing.identity} <strong className="application-client-id">{details.clientId}</strong></p>
    {action === "edit" && <>
      {nameOnly && <p>{editing.nameOnly}</p>}
      {details.profile === nativeProfile && <p>{editing.native}</p>}
      {details.profile === browserProfile && <p>{editing.browser}</p>}
      {details.postLogoutRedirectUri && <p>{editing.separate} <bdi>{details.postLogoutRedirectUri}</bdi></p>}
    </>}
    {action === "replace" && <div className="editor-notice">
      <h3 id="replacement-impact">{keyed ? replacement.keyImpact : replacement.secretImpact}</h3>
      <p id="replacement-help">{replacement.warning} {keyed ? replacement.prepareKey : replacement.prepareSecret}</p>
      {keyed && <p>{replacement.publicOnly}</p>}
    </div>}
    <CreateFields onCorrect={correct} machine={details.profile === keyedMachineProfile || details.profile === machineProfile} device={details.profile === deviceProfile} keyed={keyed} draft={draft} errors={errors} setDraft={setDraft} summary={summary} mode={action} />
    {action === "replace" && <div className="editor-notice">
      <label className="editor-confirmation" htmlFor="editor-confirmed"><input id="editor-confirmed" type="checkbox" checked={confirmed}
        onChange={event => { setConfirmed(event.target.checked); correct(draft, event.target.checked); }}
        aria-invalid={!!errors.confirmed} aria-describedby={errors.confirmed ? "replacement-help editor-confirmed-error" : "replacement-help"} required />
        {keyed ? replacement.confirmKey : replacement.confirmSecret} <bdi>{details.clientId}</bdi> {replacement.immediate}</label>
      {errors.confirmed && <p className="field-error" id="editor-confirmed-error">{errors.confirmed}</p>}
    </div>}
    <div className="actions"><Button type="submit">{action === "edit" ? editing.save : keyed ? detail.replaceKey : detail.replaceSecret}</Button><Button type="button" secondary onClick={cancel}>{registration.cancel}</Button></div>
  </form>;
}
