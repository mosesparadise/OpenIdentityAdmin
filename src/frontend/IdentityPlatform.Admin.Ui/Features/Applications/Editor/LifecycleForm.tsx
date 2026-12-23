import { useState } from "react";
import { Button } from "../../../Components/Button";
import { detail } from "./detailsText";
import { registration, retirement, statusChange as text } from "./english";
import { isKeyedProfile, keyedMachineProfile, machineProfile, validateLifecycle, type Errors, type LifecycleDraft } from "./input";
import type { Details } from "./observation";
import { useFieldErrors } from "../../../Components/useFieldErrors";

/** Explains the bounded effect before one confirmed lifecycle request. */
export function LifecycleForm({ details, enabled, retire = false, submit, cancel }: { details: Details; enabled: boolean; retire?: boolean;
  submit: (input: LifecycleDraft) => Promise<Errors>; cancel: () => void }) {
  const [draft, setDraft] = useState<LifecycleDraft>({ reason: "maintenance", confirm: false });
  const { errors, setErrors, summary, report } = useFieldErrors<keyof Errors>();
  const hasErrors = !!Object.keys(errors).length;
  function correct(next: LifecycleDraft) {
    setDraft(next);
    if (hasErrors) setErrors(validateLifecycle(next, retire).errors);
  }
  const machine = details.profile === machineProfile || details.profile === keyedMachineProfile;
  const effect = enabled ? (machine ? text.startMachine : text.start) : (machine ? text.stopMachine : text.stop);
  const description = retire ? "lifecycle-identity lifecycle-effect" : "lifecycle-effect";
  return <form className="application-editor-form" noValidate autoComplete="off" onSubmit={async event => {
    event.preventDefault();
    report(await submit(draft));
  }}>
    <p id="lifecycle-identity">{text.application} <strong className="application-client-id"><bdi>{details.clientId}</bdi></strong></p>
    <div className="editor-notice" id="lifecycle-effect">
      <p>{retire ? retirement.effect : effect}</p>
      {!retire && enabled && details.credential && <p>{isKeyedProfile(details.profile) ? text.key : text.secret} {text.expires} <time dateTime={details.credential.expiresAt}>{details.credential.expiresAt}</time></p>}
      {retire && <p>{retirement.destination}</p>}
      <p>{retire ? retirement.permission : text.permission}</p>
    </div>
    {hasErrors && <div className="editor-notice" role="alert" tabIndex={-1} ref={summary}>
      <h3>{text.review}</h3><ul>
        {errors.reason && <li><a href="#lifecycle-reason">{text.reason}: {errors.reason}</a></li>}
        {errors.confirmed && <li><a href="#lifecycle-confirm">{text.confirm}: {errors.confirmed}</a></li>}
      </ul>
    </div>}
    <label htmlFor="lifecycle-reason">{text.reason}</label>
    <select id="lifecycle-reason" required value={draft.reason} onChange={event => correct({ ...draft, reason: event.target.value })} aria-invalid={!!errors.reason}
      aria-describedby={errors.reason ? "lifecycle-reason-error" : undefined}>
      <option value="maintenance">{text.maintenance}</option><option value="security">{text.security}</option><option value="configuration">{text.configuration}</option>
    </select>
    {errors.reason && <p className="field-error" id="lifecycle-reason-error">{errors.reason}</p>}
    <label className="editor-confirmation" htmlFor="lifecycle-confirm"><input id="lifecycle-confirm" type="checkbox" checked={draft.confirm}
      onChange={event => correct({ ...draft, confirm: event.target.checked })} aria-invalid={!!errors.confirmed}
      aria-describedby={errors.confirmed ? `${description} lifecycle-confirm-error` : description} required />
      {retire ? retirement.confirm : enabled ? text.enable : text.disable}</label>
    {errors.confirmed && <p className="field-error" id="lifecycle-confirm-error">{errors.confirmed}</p>}
    <div className="actions"><Button type="submit">{retire ? retirement.action : enabled ? detail.enable : detail.disable}</Button>
      <Button type="button" secondary onClick={cancel}>{registration.cancel}</Button></div>
  </form>;
}
