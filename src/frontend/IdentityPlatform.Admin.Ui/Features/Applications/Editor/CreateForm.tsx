import { useEffect, useRef, useState } from "react";
import { Button } from "../../../Components/Button";
import { emptyDraft, type RegistrationType, type Draft, type Errors } from "./input";
const labels: Record<keyof Errors, string> = { postLogoutRedirectUri: "Sign-out return URL", kid: "Public key ID", modulus: "RSA public modulus", exponent: "RSA public exponent", origins: "Allowed browser origins", reason: "Reason", confirmed: "Confirm replacement", clientId: "Client ID", displayName: "Display name", redirectUris: "HTTPS callbacks", credentialExpiresAt: "Secret expiry (UTC)" };
/** Presents explicit, bounded registration choices with linked errors and no default credential lifetime. */
export function CreateForm({ submit, cancel }: { submit: (draft: Draft, profile: RegistrationType) => Promise<Errors>; cancel: () => void }) {
  const [profile, setProfile] = useState<RegistrationType>("web");
  const [draft, setDraft] = useState<Draft>({ ...emptyDraft });
  const [errors, setErrors] = useState<Errors>({});
  const summary = useRef<HTMLDivElement>(null);
  useEffect(() => { if (Object.keys(errors).length) summary.current?.focus(); }, [errors]);
  return <form className="application-editor-form" noValidate autoComplete="off" onSubmit={async event => { event.preventDefault(); setErrors(await submit({ ...draft }, profile)); }}>
    <label htmlFor="editor-profile">Application type</label>
    <select id="editor-profile" value={profile} onChange={event => {
      const next = event.target.value as RegistrationType;
      setProfile(next);
      setErrors({});
      setDraft(previous => ({ ...previous, postLogoutRedirectUri: "", credentialExpiresAt: "", origins: "", kid: "", modulus: "", exponent: "", redirectUris: next === "device" || next === "machine" || next === "keyed-machine" ? "" : previous.redirectUris }));
    }}>
      <option value="web">Confidential web application</option><option value="par-web">Confidential web application with required PAR</option><option value="keyed-web">Confidential web application with a public key</option><option value="machine">Machine client</option><option value="keyed-machine">Machine client with a public key</option><option value="browser">Public browser application</option><option value="native">Public native application</option><option value="device">Public device application</option>
    </select>
    {profile === "par-web" && <p>Every sign-in must start with an authenticated push to /connect/par using HTTP Basic and PKCE S256. Direct authorization requests are blocked. Clones keep this requirement.</p>}
    <CreateFields device={profile === "device"} machine={profile === "machine" || profile === "keyed-machine"} keyed={profile === "keyed-machine" || profile === "keyed-web"} native={profile === "device" || profile === "native" || profile === "browser"} browser={profile === "browser"} draft={draft} errors={errors} setDraft={setDraft} summary={summary} />
    {profile === "keyed-machine" || profile === "keyed-web" ? <p>Copy the public parameters from the application’s RSA key. Keep the private key in the application’s server-side key store.</p> : profile === "device" ? <p>The device displays a code. Users enter it on the issuer’s verification page to sign in and approve access.</p> : profile === "browser" ? <p>The browser exchanges its code with PKCE S256. Register each origin that will call the token or UserInfo endpoint.</p> : profile === "native" ? <p>Register an HTTPS callback that your operating system associates with the installed app. The app uses PKCE S256 without a client secret.</p> : <div className="editor-notice"><h3>Save the secret immediately after creation</h3><p>The generated secret is shown once. Hiding it, switching tabs, leaving this page or session expiry removes it from this view. It cannot be retrieved later. You can explicitly replace a lost secret from application details.</p></div>}
    <div className="actions"><Button type="submit">Create application</Button><Button secondary type="button" onClick={cancel}>Cancel</Button></div>
  </form>;
}

/** Renders the same linked field/error projection for initial and failed local submissions. */
export function CreateFields({ draft, errors, setDraft, summary, mode = "create", native = false, browser = false, device = false, machine = false, keyed = false }: { device?: boolean; keyed?: boolean; machine?: boolean; browser?: boolean; native?: boolean; mode?: "create" | "edit" | "replace" | "clone"; draft: Draft; errors: Errors; setDraft: React.Dispatch<React.SetStateAction<Draft>>; summary: React.RefObject<HTMLDivElement | null> }) {
  const field = (name: keyof Draft) => ({ id: `editor-${name}`, name, value: draft[name] ?? "",
    onChange: (event: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) => setDraft(value => ({ ...value, [name]: event.target.value })),
    "aria-invalid": !!errors[name], "aria-describedby": `editor-${name}-help${errors[name] ? ` editor-${name}-error` : ""}` });
  const error = (name: keyof Draft) => errors[name] && <p className="field-error" id={`editor-${name}-error`}>{errors[name]}</p>;
  return <>
    {!!Object.keys(errors).length && <div className="editor-notice" role="alert" tabIndex={-1} ref={summary}><h3>Check these fields</h3><ul>{(Object.keys(errors) as (keyof Errors)[]).map(name => <li key={name}><a href={`#editor-${name}`}>{mode === "clone" && name === "confirmed" ? "Confirm cloning" : keyed && name === "credentialExpiresAt" ? "Key expiry (UTC)" : labels[name]}: {errors[name]}</a></li>)}</ul></div>}
    {(mode === "create" || mode === "clone") && <div><label htmlFor="editor-clientId">Client ID <span>(required)</span></label><input {...field("clientId")} maxLength={100} required spellCheck={false} />
      <p id="editor-clientId-help">A unique, permanent identifier. Case-sensitive; no spaces. It cannot be renamed.</p>{error("clientId")}</div>}
    {mode !== "replace" && <><div><label htmlFor="editor-displayName">Display name <span>(required)</span></label><input {...field("displayName")} maxLength={200} required />
      <p id="editor-displayName-help">{machine ? "The name shown in the service registration." : "The application name shown during sign-in and consent."}</p>{error("displayName")}</div>
    {!machine && !device && <div><label htmlFor="editor-redirectUris">HTTPS callbacks <span>(required)</span></label><textarea {...field("redirectUris")} readOnly={mode === "clone"} rows={4} maxLength={20489} required spellCheck={false} placeholder="https://app.example/callback" />
      <p id="editor-redirectUris-help">One exact HTTPS URL per line, up to 10. No spaces, credentials or fragments. Values are not trimmed or changed.</p>{error("redirectUris")}</div>}</>}
    {browser && <div><label htmlFor="editor-origins">Allowed browser origins <span>(required)</span></label>
      <textarea {...field("origins")} rows={3} maxLength={3009} required spellCheck={false} placeholder="https://portal.example" />
      <p id="editor-origins-help">One HTTPS origin per line, up to 10. Include any non-default port. Omit the path and trailing slash.</p>{error("origins")}</div>}
    {keyed && mode !== "edit" && (["kid", "modulus", "exponent"] as const).map(name => <div key={name}>
      <label htmlFor={`editor-${name}`}>{labels[name]} <span>(required)</span></label>
      <input {...field(name)} required spellCheck={false} maxLength={name === "kid" ? 128 : 8192} />
      <p id={`editor-${name}-help`}>{name === "kid" ? "Use the key identifier from the public JWK." : name === "modulus" ? "Copy the public JWK n value. Use an RSA key of at least 3072 bits." : "Copy the public JWK e value, commonly AQAB."}</p>{error(name)}
    </div>)}
    {mode === "create" && !native && !keyed && !machine && <div><label htmlFor="editor-postLogoutRedirectUri">Sign-out return URL (optional)</label>
      <input {...field("postLogoutRedirectUri")} maxLength={2048} spellCheck={false} />
      <p id="editor-postLogoutRedirectUri-help">Enable issuer sign-out with a separate HTTPS URL without a query or fragment. Set this only at creation. Clones omit it.</p>{error("postLogoutRedirectUri")}</div>}
    {mode !== "edit" && !native && <div><label htmlFor="editor-credentialExpiresAt">{keyed ? "Key" : "Secret"} expiry (UTC) <span>(required)</span></label><input {...field("credentialExpiresAt")} maxLength={20} required spellCheck={false} placeholder="2030-12-31T23:59:59Z" />
      <p id="editor-credentialExpiresAt-help">Choose a future time in UTC: YYYY-MM-DDTHH:mm:ssZ. There is no default expiry or local-time conversion.</p>{error("credentialExpiresAt")}</div>}
  </>;
}
