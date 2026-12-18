import { useEffect, useLayoutEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { Button } from "../../../../Components/Button";
import { keyedWebProfile } from "../input";
import { bindLifecycle } from "../lifecycle";
import type { Observed } from "../observation";
import { send, population, type Change, type Review } from "./client";

type State = { kind: "closed" | "busy" } | { kind: "problem"; message: string } |
  { kind: "edit"; value: Review } | { kind: "review"; value: Review; input: Change };
const label = (mode: string) => mode === "offline" ? "Explicit consent with optional offline access" : mode === "external" ? "External preapproval" : mode === "first-party" ? "Trusted first-party" : "Explicit consent";
const expired = "This review ended. Reload application details and sign in again if needed.";
const uncertain = "The change may have completed. Reload application details to check the policy before trying again.";

/** Keep account lists within one visible browser generation and never retry an interrupted confirmation. */
export function ConsentPanel({ base, reload }: { base: Observed; reload: () => void }) {
  const [state, set] = useState<State>({ kind: "closed" });
  const heading = useRef<HTMLHeadingElement>(null);
  const active = useRef<AbortController | null>(null);
  const deadline = useRef(base.expires);
  const restore = useRef(false);
  const clear = () => { active.current?.abort(); active.current = null; set({ kind: "closed" }); };
  useEffect(() => {
    const checkDeadline = () => { if (Date.now() >= deadline.current) clear(); };
    const unbind = bindLifecycle({ suspend: clear, checkDeadline }, window, document, flushSync);
    const timer = window.setTimeout(checkDeadline, Math.max(0, deadline.current - Date.now() + 1));
    return () => { unbind(); window.clearTimeout(timer); };
  }, [state.kind]);
  useLayoutEffect(() => () => { active.current?.abort(); active.current = null; }, []);
  useLayoutEffect(() => {
    if (restore.current && (document.activeElement === document.body || document.activeElement === heading.current)) heading.current?.focus();
    restore.current = state.kind === "busy" && document.activeElement === heading.current;
  }, [state.kind]);
  async function request(input?: Change) {
    if (active.current) return;
    const controller = new AbortController();
    active.current = controller;
    restore.current = true;
    set({ kind: "busy" });
    const live = () => !controller.signal.aborted && document.visibilityState === "visible" && Date.now() < deadline.current;
    try {
      const { status, data } = await send(base, live, controller.signal, input);
      if (controller.signal.aborted) return;
      if (!live() || status === 401) set({ kind: "problem", message: expired });
      else if (status === 403) set({ kind: "problem", message: "Both preapproval and offline permissions and a recent MFA sign-in are required." });
      else if (status === 412) set({ kind: "problem", message: "The registration, account or policy changed. Reload and review the current details." });
      else if (status === 409) set({ kind: "problem", message: "Check that the application is eligible and every account ID belongs to an active account with MFA." });
      else if (!data) throw new Error();
      else if (input?.confirmed) reload();
      else {
        deadline.current = Math.min(deadline.current, Date.parse(data.expiresAt));
        if (!live()) clear();
        else set(input ? { kind: "review", value: data, input } : { kind: "edit", value: data });
      }
    } catch {
      if (!controller.signal.aborted) set({ kind: "problem", message: input?.confirmed ? uncertain : "Unable to verify the policy. Reload application details." });
    } finally { if (active.current === controller) active.current = null; }
  }
  const cancel = () => { restore.current = true; clear(); };
  return <section className="editor-notice" aria-labelledby="consent-heading">
    <h3 id="consent-heading" ref={heading} tabIndex={-1}>Sign-in consent</h3>
    {state.kind === "closed" && <Button secondary onClick={() => void request()}>Review sign-in consent</Button>}
    {state.kind === "busy" && <p role="status">Checking the application and your authority…</p>}
    {state.kind === "problem" && <><p role="alert">{state.message}</p><Button onClick={reload}>Reload application details</Button></>}
    {(state.kind === "edit" || state.kind === "review") && <>
      <Registration value={state.value} />
      {state.kind === "edit" ? <Decision value={state.value} preview={input => void request(input)} /> :
        <Confirmation value={state.value} input={state.input} confirm={() => void request({ ...state.input, confirmed: true, review: state.value.review })} />}
      <Button secondary onClick={cancel}>Cancel consent review</Button>
    </>}
  </section>;
}

/** Show the complete affected population and registration on both sides of the server review. */
function Registration({ value }: { value: Review }) {
  const app = value.application;
  return <>
    <p>Current policy <strong>{label(value.mode)}</strong>{!value.current && " (inactive, review required)"}</p>
    <Population mode={value.mode} ids={value.subjects} />
    <p>Client ID <code>{app.clientId}</code> · {app.profile === keyedWebProfile ? "Signed client assertion" : "Shared client secret"}</p>
    {app.postLogoutRedirectUri && <><h4>Sign-out return URL</h4><code>{app.postLogoutRedirectUri}</code></>}
    <h4>Registered callbacks</h4><ul>{app.redirectUris.map(uri => <li key={uri}><code>{uri}</code></li>)}</ul>
    <p>Assigned scopes <code>{["openid", ...value.additionalScopes].join(" ")}</code></p>
    <p>Changing the policy revokes this application’s existing grants and revocable tokens for all users.
      Only sign-in exceptions can skip the prompt after password and MFA. External policies deny everyone outside the approved list. Return to explicit consent before adding scopes.</p>
  </>;
}

/** Never abbreviate the set being replaced or approved. */
function Population({ mode, ids }: { mode: string; ids: string[] }) {
  if (mode === "offline") return <p>Each user chooses whether to allow access after sign-in. No preapprovals apply.</p>;
  if (mode === "explicit") return <p>All users must give consent. No administrative preapprovals.</p>;
  if (mode === "first-party") return <p>Applies to all eligible users of this organization’s application.</p>;
  return <><p>Only these local accounts are preapproved</p><ul>{ids.map(id => <li key={id}><code>{id}</code></li>)}</ul></>;
}

/** Build a new full population explicitly. No decisions or approvals are inherited from an earlier review. */
function Decision({ value, preview }: { value: Review; preview: (input: Change) => void }) {
  const [mode, choose] = useState("");
  const [reason, setReason] = useState("");
  const [text, edit] = useState("");
  const [verified, verify] = useState(false);
  const subjects = mode === "external" ? text.split("\n") : [];
  const current = value.application.enabled && Date.parse(value.application.credential!.expiresAt) > Date.now();
  const eligible = current && !value.additionalScopes.length && value.mode !== "offline";
  if (!current && value.mode === "explicit") return <p>Offline access requires an enabled web client with a current credential. Sign-in exceptions also require that openid is the only scope.</p>;
  return <form className="application-editor-form" autoComplete="off" onSubmit={e => {
    e.preventDefault();
    if (population(mode, subjects)) preview({ mode, reason, subjects, policyVersion: value.policyVersion, inventoryVerified: verified, confirmed: false, review: "" });
  }}>
    <label htmlFor="consent-mode">New sign-in policy</label>
    <select id="consent-mode" value={mode} onChange={e => { choose(e.target.value); verify(false); edit(""); }} required>
      <option value="">Choose a policy</option>
      {current && ["explicit", "offline"].includes(value.mode) && <option value="offline">Allow users to approve offline access</option>}
      {eligible && <option value="first-party">Trusted first-party</option>}
      {eligible && <option value="external">External preapproval</option>}
      {value.mode !== "explicit" && <option value="explicit">{value.mode === "offline" ? "Withdraw offline access" : "Withdraw exceptions and require explicit consent"}</option>}
    </select>
    {mode === "first-party" && <label className="editor-confirmation" htmlFor="consent-verified"><input type="checkbox" id="consent-verified" checked={verified}
      onChange={e => verify(e.target.checked)} required />I verified this client ID and every callback against our organization’s trusted application inventory.</label>}
    {mode === "external" && <>
      <label htmlFor="consent-ids">Local account IDs</label>
      <p id="consent-hint">Enter the complete replacement list of 1 to 16 distinct IDs from Users, one per line. Omitted accounts lose approval. Use immutable IDs only.</p>
      <textarea id="consent-ids" aria-describedby="consent-hint" rows={4} maxLength={7215} autoComplete="off" spellCheck={false} value={text}
        onChange={e => edit(e.target.value)} required />
      {text && !population(mode, subjects) && <p role="alert">Check for blank lines, duplicate IDs or invalid account IDs.</p>}
    </>}
    <label htmlFor="consent-reason">Reason for this change</label>
    <select id="consent-reason" value={reason} required onChange={e => setReason(e.target.value)}>
      <option value="">Choose a reason</option><option value="configuration">Configuration</option>
      <option value="maintenance">Maintenance</option><option value="security">Security</option>
    </select>
    <Button type="submit" disabled={!population(mode, subjects)}>Preview consent change</Button>
  </form>;
}

/** Require a separate deliberate confirmation after the server resolves the entire new population. */
function Confirmation({ value, input, confirm }: { value: Review; input: Change; confirm: () => void }) {
  return <form className="application-editor-form" onSubmit={e => { e.preventDefault(); confirm(); }}>
    <h4>Proposed policy · {label(value.proposedMode)}</h4>
    <Population mode={value.proposedMode} ids={value.resolvedSubjects} />
    {value.proposedMode === "offline" && <p>Each user must approve access separately. Access can continue after the browser closes for up to eight hours from MFA. Each user can withdraw access.</p>}
    {["external", "first-party"].includes(value.proposedMode) && <p>This decision restores preapproval for every eligible account covered by this policy, including accounts whose access was previously revoked.</p>}
    <p>Reason · {input.reason}</p>
    <label className="editor-confirmation" htmlFor="consent-confirm"><input id="consent-confirm" type="checkbox" required />
      I confirm the client, callbacks, affected accounts and revocation of existing access.</label>
    <Button type="submit">Confirm consent change</Button>
  </form>;
}
