import { grants } from "./english";
import { useEffect, useLayoutEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { Button } from "../../../../Components/Button";
import type { Observed } from "../observation";
import { bindLifecycle } from "../lifecycle";
import { grantClient } from "./client";
import { GrantController, type GrantState } from "./controller";

/** Shows explicit, current-permission-gated revocation and truthful committed counts with no percentage or offline-erasure claim. */
export function GrantPanel({ base }: { base: Observed }) {
  const [state, setState] = useState<GrantState>({ kind: "loading" });
  const [confirming, setConfirming] = useState(false);
  const [reason, setReason] = useState("security");
  const [confirm, setConfirm] = useState(false);
  const [invalid, setInvalid] = useState(false);
  const controller = useRef<GrantController | null>(null);
  const heading = useRef<HTMLHeadingElement>(null);
  const checkbox = useRef<HTMLInputElement>(null);
  const action = useRef<HTMLButtonElement>(null);
  const focus = useRef<"action" | "heading" | null>(null);
  useEffect(() => {
    const owner = new GrantController(grantClient(), base, setState); controller.current = owner;
    const unbind = bindLifecycle(owner, window, document, flushSync); void owner.refresh();
    return () => { unbind(); owner.dispose(); controller.current = null; };
  }, [base.details.id, base.etag, base.expires]);
  useEffect(() => { if (confirming) heading.current?.focus(); }, [confirming]);
  useLayoutEffect(() => {
    if (!confirming && focus.current) { (focus.current === "action" ? action : heading).current?.focus(); focus.current = null; }
  }, [confirming, state.kind]);
  const job = state.kind === "ready" ? state.jobs.find(value => value.state !== "succeeded") ?? state.jobs[0] : undefined;
  const available = state.kind === "ready" && base.details.enabled === false && (base.details.retired ? job?.state === "stopped" : !job || job.state === "succeeded" || job.state === "stopped");
  return <section className="editor-notice" aria-labelledby="grant-heading" aria-busy={state.kind === "loading" || state.kind === "sending"}>
    <h3 id="grant-heading" tabIndex={-1} ref={heading}>{base.details.retired ? grants.retiredTitle : grants.title}</h3>
    <p id="grant-effect">{grants.effect}</p>
    <p>{base.details.retired ? grants.retired : grants.disabled}</p>
    <div role="status" aria-live="polite" aria-atomic="true">
      {state.kind === "loading" && <p>{grants.checking}</p>}
      {state.kind === "sending" && <p>{grants.sending}</p>}
      {state.kind === "cleared" && <p>{grants.cleared}</p>}
      {job && <><p id="grant-job">{grants.reference} <span className="application-client-id">{job.id}</span></p><p>{grants.status} <strong>{job.state}</strong></p><p>{grants.authorizations} {job.authorizationCount}{grants.tokens} {job.tokenCount}.</p>
        {job.state === "stopped" && <p>{grants.stopped}{job.failure}{grants.kept}</p>}
        {job.state === "succeeded" && <p>{base.details.retired ? grants.retiredDone : base.details.enabled ? grants.enabledDone : grants.disabledDone}</p>}</>}
    </div>
    {state.kind === "problem" && <div role="alert"><p>{state.reason === "forbidden" ? grants.forbidden : state.reason === "expired" ? grants.expired : state.reason === "stale" ? grants.stale : grants.unavailable}</p>
      {state.uncertain && <><p>{grants.uncertain}</p><Button secondary onClick={() => { focus.current = "heading"; void controller.current?.recover(); }}>{grants.check}</Button></>}
      <a href="/bff/login">{grants.signIn}</a></div>}
    {state.kind === "ready" && base.details.enabled && <p>{grants.disable}</p>}
    {available && !confirming && <Button secondary ref={action} onClick={() => { setReason("security"); setConfirm(false); setInvalid(false); setConfirming(true); }}>{job?.state === "stopped" ? grants.resume : grants.revoke}</Button>}
    {available && confirming && <form className="application-editor-form" autoComplete="off" onSubmit={async event => {
      event.preventDefault(); if (!confirm) { setInvalid(true); checkbox.current?.focus(); return; }
      const sent = controller.current?.submit(reason, confirm, job?.state === "stopped" ? job.id : undefined);
      focus.current = "heading"; setConfirming(false); setConfirm(false); await sent;
    }}>
      <p id="grant-target">{grants.application} <strong>{base.details.clientId}</strong></p>
      <label htmlFor="grant-reason">{grants.reason}</label><select id="grant-reason" value={reason} onChange={event => setReason(event.target.value)}>
        <option value="security">{grants.security}</option><option value="maintenance">{grants.maintenance}</option><option value="configuration">{grants.configuration}</option></select>
      <label className="editor-confirmation" htmlFor="grant-confirm"><input ref={checkbox} id="grant-confirm" type="checkbox" checked={confirm} onChange={event => { setConfirm(event.target.checked); setInvalid(false); }} aria-invalid={invalid} aria-describedby={invalid ? "grant-target grant-error" : "grant-target"} />{grants.agree}</label>
      {invalid && <p id="grant-error" role="alert">{grants.required}</p>}
      <div className="actions"><Button type="submit" aria-describedby={job?.state === "stopped" ? "grant-target grant-job grant-effect" : "grant-target grant-effect"}>{grants.confirm} {job?.state === "stopped" ? grants.continuation : grants.revocation}</Button><Button type="button" secondary onClick={() => { focus.current = "action"; setInvalid(false); setConfirming(false); setConfirm(false); }}>{grants.cancel}</Button></div>
    </form>}
  </section>;
}
