import { useLayoutEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { Button } from "../../Components/Button";
import { bindLifecycle } from "../Applications/Editor/lifecycle";
import { readPermissions, preparePermission, unknownPreparation, type PermissionView } from "./permissions";

/** Reviews a single grant change and hands only the prepared command to the sign-in service. */
export function PermissionEditor({ id, expires, finish }: { id: string; expires: number; finish(): void }) {
  const [view, show] = useState<PermissionView | null>(null);
  const [problem, reject] = useState("");
  const [revision, reload] = useState(0);
  const [preparing, busy] = useState(false);
  const request = useRef<AbortController | null>(null);
  const sent = useRef(false);
  const writing = useRef(false);
  const heading = useRef<HTMLHeadingElement>(null);
  const deadline = useRef(expires);
  const timer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);

  function clear(message: string) {
    request.current?.abort(); clearTimeout(timer.current);
    show(null); busy(false); reject(message);
  }
  useLayoutEffect(() => {
    const current = request.current = new AbortController();
    deadline.current = expires; sent.current = false; writing.current = false;
    show(null); reject(""); busy(false);
    const checkDeadline = () => {
      if (Date.now() >= deadline.current) clear(sent.current ? unknownPreparation : "The permission review has expired. Reload to continue.");
    };
    const arm = () => { clearTimeout(timer.current); timer.current = setTimeout(checkDeadline, Math.max(0, deadline.current - Date.now())); };
    const unbind = bindLifecycle({ suspend: () => clear(sent.current ? unknownPreparation : "The permission review was cleared. Reload to continue."), checkDeadline },
      window, document, flushSync);
    arm();
    void readPermissions(id, expires, current.signal).then(result => {
      if (current.signal.aborted) return;
      if (typeof result === "string") clear(result);
      else { deadline.current = Math.min(expires, result.expires); arm(); show(result); }
    });
    return () => { unbind(); current.abort(); clearTimeout(timer.current); };
  }, [id, expires, revision]);
  useLayoutEffect(() => { heading.current?.focus(); }, [view, problem]);

  async function proceed(permission: string) {
    const current = request.current;
    if (!view || !current || current.signal.aborted || writing.current) return;
    writing.current = true; busy(true);
    const result = await preparePermission(view, permission, deadline.current, current.signal, () => { sent.current = true; });
    if (current.signal.aborted) return;
    if (typeof result === "string") { clear(result); return; }
    if (Date.now() >= Math.min(result.expires, deadline.current)) { clear(unknownPreparation); return; }
    try { window.location.assign(result.destination); }
    catch { clear(unknownPreparation); }
  }

  return <section className="applications-card application-editor" aria-labelledby="permissions-heading" aria-busy={!problem && (!view || preparing)}>
    <h2 id="permissions-heading" ref={heading} tabIndex={-1}>Role permissions</h2>
    {problem ? <p role="alert">{problem}</p> : view ? <>
      <dl className="application-detail-grid">
        <div><dt>Role</dt><dd>{view.name}</dd></div>
        <div><dt>Role ID</dt><dd className="application-client-id">{view.id}</dd></div>
      </dl>
      <PermissionSelection view={view} preparing={preparing} proceed={proceed} />
    </> : <p role="status">Loading role permissions…</p>}
    <div className="actions">
      {problem && <Button onClick={() => reload(n => n + 1)}>Reload permissions</Button>}
      <Button secondary disabled={preparing} onClick={finish}>Back to roles</Button>
    </div>
  </section>;
}

function PermissionSelection({ view, preparing, proceed }: { view: PermissionView; preparing: boolean; proceed(permission: string): Promise<void> }) {
  const [permission, select] = useState("");
  const [reviewing, review] = useState(false);
  const restore = useRef(false);
  const trigger = useRef<HTMLButtonElement>(null);
  const cancel = useRef<HTMLButtonElement>(null);
  const granted = view.granted.includes(permission);
  const available = view.allowed.filter(value => !view.granted.includes(value));
  useLayoutEffect(() => {
    if (reviewing) cancel.current?.focus();
    else if (restore.current) { restore.current = false; trigger.current?.focus(); }
  }, [reviewing]);
  if (reviewing) return <div role="group" aria-labelledby="review-permission">
    <h3 id="review-permission">{granted ? "Remove" : "Restore"} {permission} {granted ? "from" : "to"} {view.name}?</h3>
    <p>{granted ? "Members will lose this grant from the role. Another role may still grant them the same permission." :
      "Members of this role will receive this permission."} Confirm the change with your password and authenticator code on the sign-in service.</p>
    <div className="actions">
      <Button ref={cancel} secondary disabled={preparing} onClick={() => { restore.current = true; review(false); }}>Cancel review</Button>
      <Button disabled={preparing} onClick={() => void proceed(permission)}>{preparing ? "Preparing…" : "Continue to issuer"}</Button>
    </div>
  </div>;
  return <form className="application-editor-form" onSubmit={event => {
    event.preventDefault(); if (view.allowed.includes(permission)) review(true);
  }}>
    {view.granted.length ? <><h3>Current grants</h3><ul aria-label="Current grants">{view.granted.map(value => <li key={value}>{value}</li>)}</ul></> :
      <p>This role currently has no granted permissions.</p>}
    <label htmlFor="role-permission">Permission</label>
    <select id="role-permission" required value={permission} onChange={event => select(event.target.value)}>
      <option value="">Select a permission</option>
      {view.granted.length > 0 && <optgroup label="Granted — remove">{view.granted.map(value => <option key={value}>{value}</option>)}</optgroup>}
      {available.length > 0 && <optgroup label="Available to restore">{available.map(value => <option key={value}>{value}</option>)}</optgroup>}
    </select>
    <div className="actions"><Button ref={trigger} type="submit" disabled={!permission}>Review change</Button></div>
  </form>;
}
