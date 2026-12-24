import { consent, policyFeedback } from "./english";
import { useEffect, useLayoutEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { Button } from "../../../../Components/Button";
import { keyedWebProfile } from "../input";
import { bindLifecycle } from "../lifecycle";
import type { Observed } from "../observation";
import { send, population, type Change, type Review } from "./client";

type State = { kind: "closed" | "busy" } | { kind: "problem"; message: string } |
  { kind: "edit"; value: Review } | { kind: "review"; value: Review; input: Change };
const label = (mode: string) => mode === "offline" ? policyFeedback.offline : mode === "external" ? consent.external : mode === "first-party" ? consent.firstParty : policyFeedback.explicit;
const expired = policyFeedback.expired;
const uncertain = policyFeedback.uncertain;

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
      else if (status === 403) set({ kind: "problem", message: policyFeedback.denied });
      else if (status === 412) set({ kind: "problem", message: policyFeedback.stale });
      else if (status === 409) set({ kind: "problem", message: policyFeedback.invalid });
      else if (!data) throw new Error();
      else if (input?.confirmed) reload();
      else {
        deadline.current = Math.min(deadline.current, Date.parse(data.expiresAt));
        if (!live()) clear();
        else set(input ? { kind: "review", value: data, input } : { kind: "edit", value: data });
      }
    } catch {
      if (!controller.signal.aborted) set({ kind: "problem", message: input?.confirmed ? uncertain : policyFeedback.unavailable });
    } finally { if (active.current === controller) active.current = null; }
  }
  const cancel = () => { restore.current = true; clear(); };
  return <section className="editor-notice" aria-labelledby="consent-heading">
    <h3 id="consent-heading" ref={heading} tabIndex={-1}>{consent.title}</h3>
    {state.kind === "closed" && <Button secondary onClick={() => void request()}>{consent.review}</Button>}
    {state.kind === "busy" && <p role="status">{consent.checking}</p>}
    {state.kind === "problem" && <><p role="alert">{state.message}</p><Button onClick={reload}>{consent.reload}</Button></>}
    {(state.kind === "edit" || state.kind === "review") && <>
      <Registration value={state.value} />
      {state.kind === "edit" ? <Decision value={state.value} preview={input => void request(input)} /> :
        <Confirmation value={state.value} input={state.input} confirm={() => void request({ ...state.input, confirmed: true, review: state.value.review })} />}
      <Button secondary onClick={cancel}>{consent.cancel}</Button>
    </>}
  </section>;
}

/** Show the complete affected population and registration on both sides of the server review. */
function Registration({ value }: { value: Review }) {
  const app = value.application;
  return <>
    <p>{consent.current} <strong>{label(value.mode)}</strong>{!value.current && consent.inactive}</p>
    <Population mode={value.mode} ids={value.subjects} />
    <p>{consent.clientId} <code>{app.clientId}</code> · {app.profile === keyedWebProfile ? consent.assertion : consent.sharedSecret}</p>
    {app.postLogoutRedirectUri && <><h4>{consent.signOut}</h4><code>{app.postLogoutRedirectUri}</code></>}
    <h4>{consent.callbacks}</h4><ul>{app.redirectUris.map(uri => <li key={uri}><code>{uri}</code></li>)}</ul>
    <p>{consent.scopes} <code>{["openid", ...value.additionalScopes].join(" ")}</code></p>
    <p>{consent.consequence}</p>
  </>;
}

/** Never abbreviate the set being replaced or approved. */
function Population({ mode, ids }: { mode: string; ids: string[] }) {
  if (mode === "offline") return <p>{consent.offlinePopulation}</p>;
  if (mode === "explicit") return <p>{consent.explicitPopulation}</p>;
  if (mode === "first-party") return <p>{consent.firstPartyPopulation}</p>;
  return <><p>{consent.externalPopulation}</p><ul>{ids.map(id => <li key={id}><code>{id}</code></li>)}</ul></>;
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
  if (!current && value.mode === "explicit") return <p>{consent.offlineHint}</p>;
  return <form className="application-editor-form" autoComplete="off" onSubmit={e => {
    e.preventDefault();
    if (population(mode, subjects)) preview({ mode, reason, subjects, policyVersion: value.policyVersion, inventoryVerified: verified, confirmed: false, review: "" });
  }}>
    <label htmlFor="consent-mode">{consent.policy}</label>
    <select id="consent-mode" value={mode} onChange={e => { choose(e.target.value); verify(false); edit(""); }} required>
      <option value="">{consent.choose}</option>
      {current && ["explicit", "offline"].includes(value.mode) && <option value="offline">{consent.allow}</option>}
      {eligible && <option value="first-party">{consent.firstParty}</option>}
      {eligible && <option value="external">{consent.external}</option>}
      {value.mode !== "explicit" && <option value="explicit">{value.mode === "offline" ? consent.withdrawOffline : consent.withdrawExceptions}</option>}
    </select>
    {mode === "first-party" && <label className="editor-confirmation" htmlFor="consent-verified"><input type="checkbox" id="consent-verified" checked={verified}
      onChange={e => verify(e.target.checked)} required />{consent.verify}</label>}
    {mode === "external" && <>
      <label htmlFor="consent-ids">{consent.accountIds}</label>
      <p id="consent-hint">{consent.idsHint}</p>
      <textarea id="consent-ids" aria-describedby="consent-hint" rows={4} maxLength={7215} autoComplete="off" spellCheck={false} value={text}
        onChange={e => edit(e.target.value)} required />
      {text && !population(mode, subjects) && <p role="alert">{consent.invalidIds}</p>}
    </>}
    <label htmlFor="consent-reason">{consent.reason}</label>
    <select id="consent-reason" value={reason} required onChange={e => setReason(e.target.value)}>
      <option value="">{consent.chooseReason}</option><option value="configuration">{consent.configuration}</option>
      <option value="maintenance">{consent.maintenance}</option><option value="security">{consent.security}</option>
    </select>
    <Button type="submit" disabled={!population(mode, subjects)}>{consent.preview}</Button>
  </form>;
}

/** Require a separate deliberate confirmation after the server resolves the entire new population. */
function Confirmation({ value, input, confirm }: { value: Review; input: Change; confirm: () => void }) {
  return <form className="application-editor-form" onSubmit={e => { e.preventDefault(); confirm(); }}>
    <h4>{consent.proposed} {label(value.proposedMode)}</h4>
    <Population mode={value.proposedMode} ids={value.resolvedSubjects} />
    {value.proposedMode === "offline" && <p>{consent.offlineReview}</p>}
    {["external", "first-party"].includes(value.proposedMode) && <p>{consent.preapprovalReview}</p>}
    <p>{consent.reasonSummary} {input.reason}</p>
    <label className="editor-confirmation" htmlFor="consent-confirm"><input id="consent-confirm" type="checkbox" required />
      {consent.confirmDetails}</label>
    <Button type="submit">{consent.confirm}</Button>
  </form>;
}
