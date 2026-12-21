import { changeProfile } from "./profileChange";
import { entry, fields, labels, profiles, registration } from "./english";
import { useEffect, useRef, useState } from "react";
import { Button } from "../../../Components/Button";
import { checkRegistration, emptyDraft, type RegistrationType, type Draft, type Errors } from "./input";
/** Presents explicit, bounded registration choices with linked errors and no default credential lifetime. */
export function CreateForm({ submit, cancel }: { submit: (draft: Draft, profile: RegistrationType) => Promise<Errors>; cancel: () => void }) {
  const [profile, setProfile] = useState<RegistrationType>("web");
  const [draft, setDraft] = useState<Draft>({ ...emptyDraft });
  const [notice, setNotice] = useState("");
  const [errors, setErrors] = useState<Errors>({});
  const summary = useRef<HTMLDivElement>(null);
  const focusSummary = useRef(false);
  useEffect(() => {
    if (focusSummary.current) {
      summary.current?.focus();
      summary.current?.scrollIntoView({ block: "center" });
    }
    focusSummary.current = false;
  }, [errors]);
  function correct(next: Draft) {
    if (Object.keys(errors).length) setErrors(checkRegistration(next, profile, Date.now()).errors);
  }
  return <form className="application-editor-form" noValidate autoComplete="off" onSubmit={async event => {
    event.preventDefault();
    const problems = await submit({ ...draft }, profile);
    focusSummary.current = Object.keys(problems).length > 0;
    setErrors(problems);
  }}>
    <label htmlFor="editor-profile">{registration.type}</label>
    <select id="editor-profile" aria-describedby="editor-profile-help" value={profile} onChange={event => {
      const next = event.target.value as RegistrationType;
      const change = changeProfile(draft, next);
      setProfile(next);
      setErrors({});
      setDraft(change.draft);
      setNotice(change.notice);
    }}>
      {Object.entries(profiles).map(([value, choice]) => <option key={value} value={value}>{choice.name}</option>)}
    </select>
    <RegistrationFields profile={profile} notice={notice} onCorrect={correct} draft={draft} errors={errors} setDraft={setDraft} summary={summary} />
    <div className="actions"><Button type="submit">{entry.create}</Button><Button secondary type="button" onClick={cancel}>{registration.cancel}</Button></div>
  </form>;
}

/** Maps a registration choice to its guidance, fields and credential disclosure policy. */
export function RegistrationFields({ profile, notice, ...props }: {
  profile: RegistrationType;
  notice: string;
} & Pick<React.ComponentProps<typeof CreateFields>, "onCorrect" | "draft" | "errors" | "setDraft" | "summary">) {
  return <>
    <p id="editor-profile-help" aria-live="polite" aria-atomic="true">{profiles[profile].help}{notice && <strong> {notice}</strong>}</p>
    <CreateFields {...props} device={profile === "device"} machine={profile === "machine" || profile === "keyed-machine"}
      keyed={profile === "keyed-machine" || profile === "keyed-web"} browser={profile === "browser"}
      native={profile === "device" || profile === "native" || profile === "browser"} />
    {(profile === "web" || profile === "par-web" || profile === "machine") &&
      <div className="editor-notice"><h3>{registration.save}</h3><p>{registration.once}</p></div>}
  </>;
}

/** Renders the same linked field/error projection for initial and failed local submissions. */
export function CreateFields({ onCorrect, draft, errors, setDraft, summary, mode = "create", native = false, browser = false, device = false, machine = false, keyed = false }: { onCorrect?: (next: Draft) => void; device?: boolean; keyed?: boolean; machine?: boolean; browser?: boolean; native?: boolean; mode?: "create" | "edit" | "replace" | "clone"; draft: Draft; errors: Errors; setDraft: React.Dispatch<React.SetStateAction<Draft>>; summary: React.RefObject<HTMLDivElement | null> }) {
  const field = (name: keyof Draft) => ({ id: `editor-${name}`, name, value: draft[name] ?? "",
    onChange: (event: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) => {
      const next = { ...draft, [name]: event.target.value };
      setDraft(next);
      onCorrect?.(next);
    },
    "aria-invalid": !!errors[name], "aria-describedby": `editor-${name}-help${errors[name] ? ` editor-${name}-error` : ""}` });
  const error = (name: keyof Draft) => errors[name] && <p className="field-error" id={`editor-${name}-error`}>{errors[name]}</p>;
  return <>
    {!!Object.keys(errors).length && <div className="editor-notice" role="alert" tabIndex={-1} ref={summary}><h3>{fields.check}</h3><ul>{(Object.keys(errors) as (keyof Errors)[]).map(name => <li key={name}><a href={`#editor-${name}`}>{mode === "clone" && name === "confirmed" ? fields.clone : keyed && name === "credentialExpiresAt" ? fields.keyExpiry : labels[name]}: {errors[name]}</a></li>)}</ul></div>}
    {(mode === "create" || mode === "clone") && <div><label htmlFor="editor-clientId">{labels.clientId} <span>{fields.required}</span></label><input {...field("clientId")} maxLength={100} required spellCheck={false} />
      <p id="editor-clientId-help">{fields.help.clientId}</p>{error("clientId")}</div>}
    {mode !== "replace" && <><div><label htmlFor="editor-displayName">{labels.displayName} <span>{fields.required}</span></label><input {...field("displayName")} maxLength={200} required />
      <p id="editor-displayName-help">{machine ? fields.serviceName : fields.help.displayName}</p>{error("displayName")}</div>
    {!machine && !device && <div><label htmlFor="editor-redirectUris">{labels.redirectUris} <span>{fields.required}</span></label><textarea {...field("redirectUris")} readOnly={mode === "clone"} rows={4} maxLength={20489} required spellCheck={false} placeholder={fields.examples.redirectUris} />
      <p id="editor-redirectUris-help">{fields.help.redirectUris}</p>{error("redirectUris")}</div>}</>}
    {browser && <div><label htmlFor="editor-origins">{labels.origins} <span>{fields.required}</span></label>
      <textarea {...field("origins")} rows={3} maxLength={3009} required spellCheck={false} placeholder={fields.examples.origins} />
      <p id="editor-origins-help">{fields.help.origins}</p>{error("origins")}</div>}
    {keyed && mode !== "edit" && (["kid", "modulus", "exponent"] as const).map(name => <div key={name}>
      <label htmlFor={`editor-${name}`}>{labels[name]} <span>{fields.required}</span></label>
      <input {...field(name)} required spellCheck={false} maxLength={name === "kid" ? 128 : 8192} />
      <p id={`editor-${name}-help`}>{fields.help[name]}</p>{error(name)}
    </div>)}
    {mode === "create" && !native && !keyed && !machine && <div><label htmlFor="editor-postLogoutRedirectUri">{labels.postLogoutRedirectUri} {fields.optional}</label>
      <input {...field("postLogoutRedirectUri")} maxLength={2048} spellCheck={false} />
      <p id="editor-postLogoutRedirectUri-help">{fields.help.postLogoutRedirectUri}</p>{error("postLogoutRedirectUri")}</div>}
    {mode !== "edit" && !native && <div><label htmlFor="editor-credentialExpiresAt">{keyed ? fields.keyExpiry : labels.credentialExpiresAt} <span>{fields.required}</span></label><input {...field("credentialExpiresAt")} maxLength={20} required spellCheck={false} placeholder={fields.examples.credentialExpiresAt} />
      <p id="editor-credentialExpiresAt-help">{fields.help.credentialExpiresAt}</p>{error("credentialExpiresAt")}</div>}
  </>;
}
