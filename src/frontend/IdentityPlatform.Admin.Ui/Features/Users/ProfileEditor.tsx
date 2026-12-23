import { problems, profileText } from "./english";
import { useLayoutEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { useFieldErrors } from "../../Components/useFieldErrors";
import { Button } from "../../Components/Button";
import { bindLifecycle } from "../Applications/Editor/lifecycle";
import { profileClient } from "./profileClient";
import { ProfileController, type ProfileState } from "./profileController";
import { validateProfile, type FieldErrors, type Profile, type ProfileInput } from "./profile";


/** Focuses validation feedback and keeps the draft in the mounted form only. */
function ProfileForm({ base, save, cancel }: { base: Profile | null; save: (input: ProfileInput) => void; cancel: () => void }) {
  const [draft, setDraft] = useState({ userName: base?.userName ?? "", email: base?.email ?? "" });
  const unchanged = base !== null && draft.userName === base.userName && (draft.email || null) === base.email;
  const { errors, setErrors, report, summary } = useFieldErrors<keyof FieldErrors>();
  function correct(next: typeof draft) {
    setDraft(next);
    if (Object.keys(errors).length) setErrors(validateProfile(next));
  }
  return <form className="application-editor-form" autoComplete="off" noValidate onSubmit={event => {
    event.preventDefault();
    if (unchanged) return;
    const feedback = validateProfile(draft);
    if (Object.keys(feedback).length) { report(feedback); return; }
    save({ userName: draft.userName, email: draft.email || null });
  }}>
    {Object.keys(errors).length > 0 && <div className="editor-notice" ref={summary} tabIndex={-1} role="alert">
      <h3>{profileText.review}</h3><ul>{Object.entries(errors).map(([field, error]) =>
        <li key={field}><a href={"#user-profile-" + field}>{error}</a></li>)}</ul>
    </div>}
    {base ? <p>{profileText.id} <strong className="application-client-id">{base.id}</strong> · {base.enabled ? profileText.enabled : profileText.disabled}</p>
      : <p>{profileText.credential}</p>}
    <div><label htmlFor="user-profile-userName">{profileText.username}</label>
      <input id="user-profile-userName" name="userName" value={draft.userName} onChange={event => correct({ ...draft, userName: event.target.value })} required maxLength={256}
        autoCapitalize="none" spellCheck={false} aria-invalid={!!errors.userName} aria-describedby={errors.userName ? "user-name-help user-name-error" : "user-name-help"} />
      <p id="user-name-help">{profileText.hint}</p>
      {errors.userName && <p className="field-error" id="user-name-error">{errors.userName}</p>}
    </div>
    <div><label htmlFor="user-profile-email">{profileText.email}</label>
      <input id="user-profile-email" name="email" inputMode="email" type="text" value={draft.email} onChange={event => correct({ ...draft, email: event.target.value })} maxLength={256}
        autoCapitalize="none" spellCheck={false} aria-invalid={!!errors.email} aria-describedby={errors.email ? "user-email-help user-email-error" : "user-email-help"} />
      <p id="user-email-help">{base ? profileText.emailChange : profileText.emailNew}</p>
      {errors.email && <p className="field-error" id="user-email-error">{errors.email}</p>}
    </div>
    <div className="actions"><Button type="submit" disabled={unchanged}>{base ? profileText.save : profileText.create}</Button>
      <Button type="button" secondary onClick={cancel}>{profileText.cancel}</Button></div>
  </form>;
}

/** Removes the draft and profile synchronously at a history, visibility, session or observation boundary. */
export function ProfileEditor({ id, expires, finish }: { id: string | null; expires: number; finish: (message?: string) => void }) {
  const [state, setState] = useState<ProfileState>({ kind: "loading" });
  const owner = useRef<ProfileController | null>(null);
  const heading = useRef<HTMLHeadingElement>(null);
  useLayoutEffect(() => {
    const controller = new ProfileController(id, expires, profileClient(), setState, finish);
    owner.current = controller;
    const unbind = bindLifecycle(controller, window, document, flushSync);
    void controller.open();
    return () => { unbind(); controller.dispose(); owner.current = null; };
  }, [id, expires, finish]);
  useLayoutEffect(() => { heading.current?.focus(); }, [state]);
  const title = state.kind === "form" ? id === null ? profileText.create : profileText.edit
    : state.kind === "loading" ? profileText.loading : state.kind === "saving" ? profileText.saving : problems[state.reason][0];
  return <section className="applications-card application-editor" aria-labelledby="user-editor-heading" aria-busy={state.kind === "loading" || state.kind === "saving"}>
    <h2 tabIndex={-1} id="user-editor-heading" aria-describedby={state.kind === "problem" ? "user-editor-problem" : undefined} ref={heading}>{title}</h2>
    {state.kind === "form" && <ProfileForm base={state.base} save={input => void owner.current?.save(input)} cancel={() => finish()} />}
    {state.kind === "problem" && <><p className="editor-help" id="user-editor-problem">{problems[state.reason][1]}</p><div className="actions">
      {state.reason === "stale" && id !== null && <Button onClick={() => void owner.current?.open()}>{profileText.reload}</Button>}
      {(state.reason === "expired" || state.reason === "forbidden") && <Button asChild><a href="/bff/login">{profileText.signIn}</a></Button>}
      <Button secondary onClick={() => finish()}>{profileText.back}</Button>
    </div></>}
  </section>;
}
