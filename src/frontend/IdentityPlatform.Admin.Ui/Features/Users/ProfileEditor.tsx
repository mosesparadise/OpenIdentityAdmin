import { useLayoutEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { Button } from "../../Components/Button";
import { bindLifecycle } from "../Applications/Editor/lifecycle";
import { profileClient } from "./profileClient";
import { ProfileController, type ProfileState } from "./profileController";
import { validateProfile, type FieldErrors, type Profile, type ProfileInput } from "./profile";

const problems = {
  expired: ["User editing has expired", "Return to the directory to check your access. Sign in again if your session has ended."],
  forbidden: ["User editing is restricted", "Saving users requires user-management permission and a recent MFA sign-in."],
  missing: ["User could not be found", "Return to the directory to check the current users."],
  invalid: ["User details could not be accepted", "Review the username and email address before submitting again."],
  protected: ["This user is protected", "Profile editing is available only for ordinary accounts. Return to the directory to choose another user."],
  conflict: ["User could not be saved", "Review the username and email for conflicts. Only ordinary accounts can be edited here."],
  stale: ["User has changed", "Reload the user to review the latest details before editing again."],
  unavailable: ["User editor is unavailable", "Return to the directory and try opening the editor again."],
  cleared: ["User editor was cleared", "Return to the directory to start again."],
  unknown: ["Save could not be confirmed", "Your change may have been saved. Check the directory and current user details before submitting again."]
} as const;

/** Focuses validation feedback and keeps the draft in the mounted form only. */
function ProfileForm({ base, save, cancel }: { base: Profile | null; save: (input: ProfileInput) => void; cancel: () => void }) {
  const [draft, setDraft] = useState({ userName: base?.userName ?? "", email: base?.email ?? "" });
  const unchanged = base !== null && draft.userName === base.userName && (draft.email || null) === base.email;
  const [errors, setErrors] = useState<FieldErrors>({});
  const summary = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => { if (Object.keys(errors).length) summary.current?.focus(); }, [errors]);
  return <form className="application-editor-form" autoComplete="off" noValidate onSubmit={event => {
    event.preventDefault();
    if (unchanged) return;
    const feedback = validateProfile(draft);
    if (Object.keys(feedback).length) { setErrors(feedback); return; }
    save({ userName: draft.userName, email: draft.email || null });
  }}>
    {Object.keys(errors).length > 0 && <div className="editor-notice" ref={summary} tabIndex={-1} role="alert">
      <h3>Review the highlighted fields</h3><ul>{Object.entries(errors).map(([field, error]) =>
        <li key={field}><a href={"#user-profile-" + field}>{error}</a></li>)}</ul>
    </div>}
    {base ? <p>User ID <strong className="application-client-id">{base.id}</strong> · {base.enabled ? "Enabled" : "Disabled"}</p>
      : <p>The new user will need a sign-in credential before they can sign in.</p>}
    <div><label htmlFor="user-profile-userName">Username</label>
      <input id="user-profile-userName" name="userName" value={draft.userName} onChange={event => setDraft({ ...draft, userName: event.target.value })} required maxLength={256}
        autoCapitalize="none" spellCheck={false} aria-invalid={!!errors.userName} aria-describedby={errors.userName ? "user-name-error" : undefined} />
      {errors.userName && <p className="field-error" id="user-name-error">{errors.userName}</p>}
    </div>
    <div><label htmlFor="user-profile-email">Email address</label>
      <input id="user-profile-email" name="email" inputMode="email" type="text" value={draft.email} onChange={event => setDraft({ ...draft, email: event.target.value })} maxLength={256}
        autoCapitalize="none" spellCheck={false} aria-invalid={!!errors.email} aria-describedby={errors.email ? "user-email-help user-email-error" : "user-email-help"} />
      <p id="user-email-help">{base ? "Optional. Changing the address clears its confirmation." : "Optional. The address starts unconfirmed."}</p>
      {errors.email && <p className="field-error" id="user-email-error">{errors.email}</p>}
    </div>
    <div className="actions"><Button type="submit" disabled={unchanged}>{base ? "Save changes" : "Create user"}</Button>
      <Button type="button" secondary onClick={cancel}>Cancel</Button></div>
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
  const title = state.kind === "form" ? id === null ? "Create user" : "Edit user"
    : state.kind === "loading" ? "Loading user…" : state.kind === "saving" ? "Saving user…" : problems[state.reason][0];
  return <section className="applications-card application-editor" aria-labelledby="user-editor-heading" aria-busy={state.kind === "loading" || state.kind === "saving"}>
    <h2 tabIndex={-1} id="user-editor-heading" ref={heading}>{title}</h2>
    {state.kind === "form" && <ProfileForm base={state.base} save={input => void owner.current?.save(input)} cancel={() => finish()} />}
    {state.kind === "problem" && <><p className="editor-help">{problems[state.reason][1]}</p><div className="actions">
      {state.reason === "stale" && id !== null && <Button onClick={() => void owner.current?.open()}>Reload user</Button>}
      {(state.reason === "expired" || state.reason === "forbidden") && <Button asChild><a href="/bff/login">Sign in</a></Button>}
      <Button secondary onClick={() => finish()}>Back to users</Button>
    </div></>}
  </section>;
}
