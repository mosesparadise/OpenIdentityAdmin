import { useEffect, useLayoutEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { Button } from "../../../../Components/Button";
import { assignment as text } from "./english";
import { machineProfile, keyedMachineProfile } from "../input";
import type { Observed } from "../observation";
import { bindLifecycle } from "../lifecycle";
import { scopeClient } from "./client";
import { ScopeController, type ScopeState } from "./controller";

/** Keeps deliberate scope assignment in the existing editor with explicit consent consequences and safe recovery. */
export function ScopePanel({ base, reload }: { base: Observed; reload: () => void }) {
  const [state, setState] = useState<ScopeState>({ kind: "loading" });
  const [search, setSearch] = useState("");
  const [confirm, setConfirm] = useState(false);
  const [invalid, setInvalid] = useState(false);
  const controller = useRef<ScopeController | null>(null);
  const heading = useRef<HTMLHeadingElement>(null);
  const focus = useRef<{ initial: boolean; active: Element | null } | null>(null);
  const reloadRef = useRef(reload); reloadRef.current = reload;
  useEffect(() => {
    const owner = new ScopeController(scopeClient(), base, setState, () => reloadRef.current()); controller.current = owner;
    const unbind = bindLifecycle(owner, window, document, flushSync); void owner.load();
    return () => { unbind(); owner.dispose(); controller.current = null; };
  }, [base.details.id, base.etag, base.expires]);
  useLayoutEffect(() => {
    const request = focus.current;
    if (!request || state.kind === "ready") return;
    const owns = request.initial ? document.activeElement === request.active || !request.active?.isConnected && document.activeElement === document.body : document.activeElement === heading.current;
    if (owns) heading.current?.focus();
    focus.current = state.kind === "sending" && owns ? { initial: false, active: heading.current } : null;
  }, [state.kind]);
  const machine = base.details.profile === machineProfile || base.details.profile === keyedMachineProfile;
  const ready = state.kind === "ready" ? state : null;
  return <section className="editor-notice" aria-labelledby="application-scopes-heading" aria-busy={state.kind === "loading" || state.kind === "sending" || ready?.searching}>
    <h3 id="application-scopes-heading" tabIndex={-1} ref={heading} aria-describedby={invalid && ready ? "assignment-error" : undefined}>{text.title}</h3>
    <p id="scope-assignment-warning">{machine ? text.service : text.warning}</p>
    <p>{text.access}</p>
    <div role="status" aria-live="polite" aria-atomic="true">
      {state.kind === "loading" && <p>{text.loading}</p>}
      {state.kind === "sending" && <p>{text.saving}</p>}
      {state.kind === "saved" && <p>{text.saved}</p>}
      {state.kind === "cleared" && <p>{text.cleared}</p>}
      {ready && <p>{machine ? (ready.assignment.scopes.length ? text.serviceAssigned : text.serviceEmpty) : ready.assignment.scopes.length ? text.assigned : text.original}</p>}
    </div>
    {state.kind === "problem" && <div role="alert"><p>{state.reason === "forbidden" ? text.forbidden : state.reason === "expired" ? text.expired : state.reason === "stale" ? text.stale : state.reason === "conflict" ? text.conflict : text.unavailable}</p>
      {state.uncertain && <p>{text.uncertain}</p>}
      <Button secondary onClick={reload}>{text.reload}</Button><a href="/bff/login">{text.signIn}</a></div>}
    {state.kind === "cleared" && <Button secondary onClick={reload}>{text.reload}</Button>}
    {ready && <>
      <h4>{text.selected} ({ready.selected.length}/32)</h4>
      {ready.selected.length ? <ul>{ready.selected.map(name => <li key={name}><span className="application-client-id">{name}</span>{" "}<Button secondary onClick={() => { controller.current?.toggle(name, false); setConfirm(false); heading.current?.focus(); }}>{text.remove} {name}</Button></li>)}</ul> : <p>{text.empty}</p>}
      <form className="application-editor-form" onSubmit={event => { event.preventDefault(); void controller.current?.search(search, 1); }}>
        <label htmlFor="assignment-scope-search">{text.searchLabel}</label>
        <input id="assignment-scope-search" value={search} maxLength={100} onChange={event => setSearch(event.target.value)} autoComplete="off" />
        <Button type="submit" secondary disabled={ready.searching}>{text.search}</Button>
      </form>
      {ready.catalogueDenied ? <p>{text.denied}</p> : <>
        <fieldset disabled={ready.searching}><legend>{text.legend}</legend>
          {ready.choices.length ? ready.choices.map(item => <label className="editor-confirmation" key={item.id}><input type="checkbox" checked={ready.selected.includes(item.name)}
            disabled={!ready.selected.includes(item.name) && (!item.enabled || ready.selected.length >= 32)}
            onChange={event => { controller.current?.toggle(item.name, event.target.checked); setConfirm(false); }} />{item.name} — {item.displayName}{!item.enabled && text.disabled}</label>) : <p>{text.noMatch}</p>}
        </fieldset>
        <div className="actions"><Button secondary disabled={ready.searching || ready.page === 1} onClick={() => { void controller.current?.search(ready.search, ready.page - 1); }}>{text.previous}</Button>
          <span>{text.page} {ready.page}</span><Button secondary disabled={ready.searching || ready.page >= 10000 || !ready.hasMore} onClick={() => { void controller.current?.search(ready.search, ready.page + 1); }}>{text.next}</Button></div>
      </>}
      <form className="application-editor-form" onSubmit={event => {
        event.preventDefault(); if (!confirm) { setInvalid(true); heading.current?.focus(); return; }
        focus.current = { initial: true, active: document.activeElement };
        setInvalid(false); setConfirm(false); void controller.current?.save(true);
      }}>
        <label className="editor-confirmation" htmlFor="assignment-confirm"><input id="assignment-confirm" type="checkbox" checked={confirm} onChange={event => { setConfirm(event.target.checked); setInvalid(false); }} aria-invalid={invalid} aria-describedby={invalid ? "assignment-error scope-assignment-warning" : "scope-assignment-warning"} />{machine ? text.serviceConfirm : text.confirm}</label>
        {invalid && <p id="assignment-error" role="alert">{text.invalid}</p>}
        <Button type="submit" disabled={ready.searching}>{text.save}</Button>
      </form>
    </>}
  </section>;
}
