import { useLayoutEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { Button } from "../../Components/Button";
import { bindLifecycle } from "../Applications/Editor/lifecycle";
import { accountStatus, unknownOutcome, type DisableReason, type Status } from "./disablement";

export function DisableAccount({ id, expires, finish }: { id: string; expires: number; finish(message?: string): void }) {
  const [view, show] = useState<Status | null>(null);
  const [reason, choose] = useState<DisableReason | "">("");
  const [problem, reject] = useState("");
  const [revision, reload] = useState(0);
  const [saving, busy] = useState(false);
  const owner = useRef<AbortController | null>(null);
  const deadline = useRef(expires);
  const sent = useRef(false);
  const writing = useRef(false);
  const heading = useRef<HTMLHeadingElement>(null);
  useLayoutEffect(() => {
    const request = owner.current = new AbortController();
    let timer: ReturnType<typeof setTimeout>;
    deadline.current = expires; writing.current = false; sent.current = false;
    show(null); choose(""); reject(""); busy(false);
    function clear() {
      request.abort(); clearTimeout(timer); show(null); choose(""); busy(false);
      reject(sent.current ? unknownOutcome : "The account view was cleared. Reload its current status.");
    }
    const checkDeadline = () => { if (Date.now() >= deadline.current) clear(); };
    const unbind = bindLifecycle({ suspend: clear, checkDeadline }, window, document, flushSync);
    timer = setTimeout(checkDeadline, Math.max(0, expires - Date.now()));
    void accountStatus(id, expires, request.signal).then(result => {
      if (request.signal.aborted) return;
      if (typeof result === "string") { reject(result); return; }
      deadline.current = Math.min(expires, result.expires);
      clearTimeout(timer); timer = setTimeout(checkDeadline, Math.max(0, deadline.current - Date.now()));
      show(result);
    });
    return () => { unbind(); request.abort(); clearTimeout(timer); };
  }, [id, expires, revision]);
  useLayoutEffect(() => { heading.current?.focus(); }, [view, problem]);

  async function confirm() {
    const request = owner.current;
    if (!view?.enabled || !reason || !request || request.signal.aborted || writing.current) return;
    writing.current = true; busy(true);
    const result = await accountStatus(id, deadline.current, request.signal, { reason, original: view, onSend: () => { sent.current = true; } });
    if (request.signal.aborted) return;
    if (typeof result === "string") { show(null); choose(""); busy(false); reject(result); }
    else finish("Account disabled.");
  }
  return <section className="applications-card application-editor" aria-labelledby="disable-title" aria-busy={!problem && (!view || saving)}>
    <h2 ref={heading} tabIndex={-1} id="disable-title">Disable account</h2>
    {problem ? <p role="alert">{problem}</p> : view ? <>
      <p>{view.userName} · <span className="application-client-id">{id}</span></p>
      {view.enabled ? <form className="application-editor-form" onSubmit={event => { event.preventDefault(); void confirm(); }}>
        <p>Sign-in and token renewal will stop. Local sessions and active grants will be revoked.
          APIs that validate tokens offline may accept an existing access token until it expires, plus their allowed clock skew.</p>
        <label htmlFor="disable-reason">Reason for disablement</label>
        <select id="disable-reason" required disabled={saving} value={reason} onChange={event => {
          const next = event.target.value; choose(next === "offboarding" || next === "security" ? next : "");
        }}><option value="">Select a reason</option><option value="offboarding">Offboarding</option><option value="security">Security</option></select>
        <div className="actions"><Button type="submit" disabled={!reason || saving}>{saving ? "Disabling…" : "Confirm disablement"}</Button>
          <Button secondary type="button" disabled={saving} onClick={() => finish()}>Cancel disablement</Button></div>
      </form> : <p role="status">This account is already disabled.</p>}
    </> : <p role="status">Loading account status…</p>}
    {problem && <Button onClick={() => reload(value => value + 1)}>Reload account status</Button>}
    {(!view?.enabled || problem) && <Button secondary onClick={() => finish()}>Back to users</Button>}
  </section>;
}
