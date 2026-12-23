import { membership } from "./english";
import { useLayoutEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { Button } from "../../Components/Button";
import { bindLifecycle } from "../Applications/Editor/lifecycle";
import { validText } from "../Collection/observation";
import { loadMembership, membershipLimit, unknownOutcome, type Membership } from "./memberships";

export function MembershipEditor({ id, expires, finish }: { id: string; expires: number; finish: () => void }) {
  const [revision, reload] = useState(0);
  const [view, show] = useState<Membership | null>(null);
  const [selected, select] = useState<Membership["roles"][number] | null>(null);
  const [roleId, edit] = useState("");
  const [notice, announce] = useState("");
  const [problem, reject] = useState("");
  const [saving, busy] = useState(false);
  const [invalid, flag] = useState(false);
  const owner = useRef<AbortController | null>(null);
  const sent = useRef(false);
  const writing = useRef(false);
  const deadline = useRef(expires);
  const timer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);
  const heading = useRef<HTMLHeadingElement>(null);
  const cancel = useRef<HTMLButtonElement>(null);
  const trigger = useRef<HTMLButtonElement | null>(null);
  const field = useRef<HTMLInputElement>(null);

  function clear(message: string) {
    owner.current?.abort(); clearTimeout(timer.current);
    show(null); select(null); edit(""); announce(""); busy(false); flag(false); reject(message);
  }
  function checkDeadline() {
    if (Date.now() >= deadline.current) clear(sent.current ? unknownOutcome : membership.expired);
  }
  function display(next: Membership) {
    clearTimeout(timer.current);
    deadline.current = Math.min(expires, next.expires);
    timer.current = setTimeout(checkDeadline, Math.max(0, deadline.current - Date.now()));
    show(next); writing.current = false; sent.current = false; busy(false);
  }
  useLayoutEffect(() => {
    const request = owner.current = new AbortController();
    sent.current = false; writing.current = false; deadline.current = expires;
    show(null); select(null); edit(""); announce(""); reject(""); flag(false); busy(false);
    const unbind = bindLifecycle({ suspend: () => clear(sent.current ? unknownOutcome : membership.cleared), checkDeadline }, window, document, flushSync);
    timer.current = setTimeout(checkDeadline, Math.max(0, expires - Date.now()));
    void loadMembership(id, expires, request.signal).then(result => {
      if (request.signal.aborted) return;
      if (typeof result === "string") clear(result); else display(result);
    });
    return () => { unbind(); request.abort(); clearTimeout(timer.current); };
  }, [id, expires, revision]);
  useLayoutEffect(() => { heading.current?.focus(); }, [view, problem]);

  useLayoutEffect(() => {
    if (selected) cancel.current?.focus();
    else { trigger.current?.focus(); trigger.current = null; }
  }, [selected]);

  const atLimit = !!view && view.roles.length >= membershipLimit;
  const assignable = (value: string) => validText(value, 450) && !view?.roles.some(role => role.id === value);
  async function changeRole(remove: boolean) {
    const request = owner.current;
    if (!view || !request || request.signal.aborted || writing.current) return;
    if (remove && !selected) return;
    if (!remove && atLimit) return;
    if (!remove && !assignable(roleId)) { announce(""); flag(true); field.current?.focus(); return; }
    writing.current = true; busy(true); announce("");
    const result = await loadMembership(id, deadline.current, request.signal, { roleId: remove ? selected!.id : roleId, remove, original: view, onSend: () => { sent.current = true; } });
    if (request.signal.aborted) return;
    if (typeof result === "string") { clear(result); return; }
    edit(""); select(null); flag(false); display(result); announce(remove ? membership.removed : membership.added);
  }
  return <section className="applications-card application-editor" aria-labelledby="membership-title" aria-busy={!problem && (!view || saving)}>
    <h2 ref={heading} tabIndex={-1} id="membership-title">{membership.heading}</h2>
    {problem ? <p role="alert">{problem}</p> : view ? <>
      <p id="membership-target">{membership.id} <strong className="application-client-id">{id}</strong></p>
      <div role="status">{notice}</div>
      {view.roles.length ? <ul aria-label={membership.assigned}>{view.roles.map(role => <li key={role.id}>{role.name} · {role.id}{" "}
        <Button secondary disabled={saving || selected !== null} aria-label={`${membership.remove} ${role.name} (${role.id})`}
          onClick={event => { trigger.current = event.currentTarget; select(role); announce(""); }}>{membership.remove}</Button></li>)}</ul> : <p>{membership.empty}</p>}
      {selected ? <div role="group" aria-labelledby="confirm-role-removal">
        <p id="confirm-role-removal">{membership.remove} {selected.name} ({selected.id}{membership.fromUser}</p>
        <div className="actions">
          <Button aria-describedby="confirm-role-removal membership-target" disabled={saving} onClick={() => void changeRole(true)}>{saving ? membership.removing : membership.confirm}</Button>
          <Button ref={cancel} secondary disabled={saving} onClick={() => select(null)}>{membership.cancel}</Button>
        </div>
      </div> : atLimit ? <p>{membership.limit}</p> : <form className="application-editor-form" noValidate autoComplete="off" onSubmit={event => { event.preventDefault(); void changeRole(false); }}>
        <label htmlFor="assign-role-id">{membership.custom}</label>
        <input ref={field} id="assign-role-id" value={roleId} maxLength={450} disabled={saving} aria-invalid={invalid}
          aria-describedby={invalid ? "membership-help membership-error" : "membership-help"} onChange={e => { edit(e.target.value); announce(""); if (invalid) flag(!assignable(e.target.value)); }} />
        <p id="membership-help">{membership.help}</p>
        {invalid && <p className="field-error" role="alert" id="membership-error">{membership.invalid}</p>}
        <div className="actions"><Button type="submit" aria-describedby="membership-target" disabled={saving}>{saving ? membership.assigning : membership.assign}</Button></div>
      </form>}</> : <p role="status">{membership.loading}</p>}
    <div className="actions">
      {problem && <Button onClick={() => reload(value => value + 1)}>{membership.reload}</Button>}
      <Button secondary disabled={saving} onClick={() => finish()}>{membership.back}</Button>
    </div>
  </section>;
}
