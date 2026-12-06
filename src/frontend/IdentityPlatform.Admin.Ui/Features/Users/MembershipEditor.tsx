import { useLayoutEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { Button } from "../../Components/Button";
import { bindLifecycle } from "../Applications/Editor/lifecycle";
import { validText } from "../Collection/observation";
import { loadMembership, unknownOutcome, type Membership } from "./memberships";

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
    if (Date.now() >= deadline.current) clear(sent.current ? unknownOutcome : "The membership view has expired. Reload to continue.");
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
    const unbind = bindLifecycle({ suspend: () => clear(sent.current ? unknownOutcome : "The membership view was cleared."), checkDeadline }, window, document, flushSync);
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

  async function changeRole(remove: boolean) {
    const request = owner.current;
    if (!view || !request || request.signal.aborted || writing.current) return;
    if (remove && !selected) return;
    if (!remove && (!validText(roleId, 450) || view.roles.some(role => role.id === roleId))) { flag(true); field.current?.focus(); return; }
    writing.current = true; busy(true); announce("");
    const result = await loadMembership(id, deadline.current, request.signal, { roleId: remove ? selected!.id : roleId, remove, original: view, onSend: () => { sent.current = true; } });
    if (request.signal.aborted) return;
    if (typeof result === "string") { clear(result); return; }
    edit(""); select(null); flag(false); display(result); announce(remove ? "Role removed." : "Role assigned.");
  }
  return <section className="applications-card application-editor" aria-labelledby="membership-title" aria-busy={!problem && (!view || saving)}>
    <h2 ref={heading} tabIndex={-1} id="membership-title">Role memberships</h2>
    {problem ? <p role="alert">{problem}</p> : view ? <>
      <p>User ID <strong className="application-client-id">{id}</strong></p>
      <div role="status">{notice}</div>
      {view.roles.length ? <ul aria-label="Assigned roles">{view.roles.map(role => <li key={role.id}>{role.name} · {role.id}{" "}
        <Button secondary disabled={saving || selected !== null} aria-label={`Remove ${role.name} (${role.id})`}
          onClick={event => { trigger.current = event.currentTarget; select(role); announce(""); }}>Remove</Button></li>)}</ul> : <p>No roles assigned.</p>}
      {selected ? <div role="group" aria-labelledby="confirm-role-removal">
        <p id="confirm-role-removal">Remove {selected.name} ({selected.id}) from this user?</p>
        <div className="actions">
          <Button disabled={saving} onClick={() => void changeRole(true)}>{saving ? "Removing…" : "Confirm removal"}</Button>
          <Button ref={cancel} secondary disabled={saving} onClick={() => select(null)}>Cancel removal</Button>
        </div>
      </div> : <form className="application-editor-form" noValidate autoComplete="off" onSubmit={event => { event.preventDefault(); void changeRole(false); }}>
        <label htmlFor="assign-role-id">Custom role ID</label>
        <input ref={field} id="assign-role-id" value={roleId} maxLength={450} disabled={saving} aria-invalid={invalid}
          aria-describedby={invalid ? "membership-error" : "membership-help"} onChange={e => { edit(e.target.value); flag(false); }} />
        <p id="membership-help">Use the ID of a custom role from the Roles directory.</p>
        {invalid && <p className="field-error" role="alert" id="membership-error">Enter an existing role ID that is not already assigned.</p>}
        <div className="actions"><Button type="submit" disabled={saving || view.roles.length >= 64}>{saving ? "Assigning…" : "Assign role"}</Button></div>
      </form>}</> : <p role="status">Loading memberships…</p>}
    <div className="actions">
      {problem && <Button onClick={() => reload(value => value + 1)}>Reload memberships</Button>}
      <Button secondary disabled={saving} onClick={() => finish()}>Back to users</Button>
    </div>
  </section>;
}
