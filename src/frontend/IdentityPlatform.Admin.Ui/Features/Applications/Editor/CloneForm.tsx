import { useState } from "react";
import { Button } from "../../../Components/Button";
import { CreateFields } from "./CreateForm";
import { detail } from "./detailsText";
import { cloning, registration } from "./english";
import { emptyDraft, validateClone, type CloneDraft, type Draft, type Errors } from "./input";
import type { Observed } from "./observation";
import { useFieldErrors } from "../../../Components/useFieldErrors";

/** Reviews one source version without editable callbacks/scopes and requires explicit new identity, expiry and confirmation. */
export function CloneForm({ base, submit, cancel }: { base: Observed & { scopes: string[] }; submit: (draft: CloneDraft) => Promise<Errors>; cancel: () => void }) {
  const [draft, setDraft] = useState<Draft>({ ...emptyDraft, displayName: base.details.displayName!, redirectUris: base.details.redirectUris.join("\n") });
  const [confirmed, setConfirmed] = useState(false);
  const { errors, setErrors, summary, report } = useFieldErrors<keyof Errors>();
  function destination({ clientId, displayName, credentialExpiresAt }: Draft, accepted: boolean): CloneDraft {
    return { confirmed: accepted, clientId, displayName, credentialExpiresAt };
  }
  function correct(next: Draft, accepted = confirmed) {
    if (Object.keys(errors).length) setErrors(validateClone(destination(next, accepted), base.details, Date.now()).errors);
  }
  return <form className="application-editor-form" noValidate autoComplete="off" onSubmit={async event => {
    event.preventDefault();
    report(await submit(destination(draft, confirmed)));
  }}>
    <p>{cloning.from} <strong className="application-client-id"><bdi>{base.details.clientId}</bdi></strong></p>
    <p>{cloning.separate}</p>
    {base.details.postLogoutRedirectUri && <p>{cloning.logout}</p>}
    {base.details.requirePar && <p>{cloning.par}</p>}
    <CreateFields mode="clone" draft={draft} errors={errors} setDraft={setDraft} summary={summary} onCorrect={correct} />
    <div><h3>{cloning.assignments}</h3>{base.scopes.length ? <ul>{base.scopes.map(scope => <li key={scope}><bdi>{scope}</bdi></li>)}</ul> : <p>{cloning.empty}</p>}
      <p>{cloning.version}</p></div>
    <div><label htmlFor="editor-confirmed"><input id="editor-confirmed" type="checkbox" checked={confirmed} required
      onChange={event => { setConfirmed(event.target.checked); correct(draft, event.target.checked); }}
      aria-invalid={!!errors.confirmed} aria-describedby={errors.confirmed ? "clone-warning editor-confirmed-error" : "clone-warning"} /> {cloning.confirm}</label>
      {errors.confirmed && <p id="editor-confirmed-error" className="field-error">{errors.confirmed}</p>}</div>
    <p id="clone-warning">{cloning.warning}</p>
    <div className="actions"><Button type="submit">{detail.clone}</Button><Button secondary type="button" onClick={cancel}>{registration.cancel}</Button></div>
  </form>;
}
