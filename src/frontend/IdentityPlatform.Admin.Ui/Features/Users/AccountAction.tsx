import { actionText } from "./english";
import { useLayoutEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { Button } from "../../Components/Button";
import { bindLifecycle } from "../Applications/Editor/lifecycle";
import { accountStatus, unknownOutcome, unknownUnlock, unknownRecovery, type AccountActionKind, type DisableReason, type Status } from "./disablement";

export function AccountAction({ id, expires, finish, kind }: { id: string; kind: AccountActionKind; expires: number; finish(message?: string): void }) {
  const unlock = kind === "unlock";
  const recover = kind === "recover";
  const disable = kind === "disable";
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
      reject(sent.current ? (recover ? unknownRecovery : unlock ? unknownUnlock : unknownOutcome) : actionText.cleared);
    }
    const checkDeadline = () => { if (Date.now() >= deadline.current) clear(); };
    const unbind = bindLifecycle({ suspend: clear, checkDeadline }, window, document, flushSync);
    timer = setTimeout(checkDeadline, Math.max(0, expires - Date.now()));
    void accountStatus(id, expires, request.signal, undefined, kind).then(result => {
      if (request.signal.aborted) return;
      if (typeof result === "string") { reject(result); return; }
      deadline.current = Math.min(expires, result.expires);
      clearTimeout(timer); timer = setTimeout(checkDeadline, Math.max(0, deadline.current - Date.now()));
      show(result);
    });
    return () => { unbind(); request.abort(); clearTimeout(timer); };
  }, [id, expires, revision, kind, recover, unlock]);
  useLayoutEffect(() => { heading.current?.focus(); }, [view, problem]);

  const eligible = view?.enabled && (!unlock || view.locked === true);

  async function confirm() {
    const request = owner.current;
    if (!view || !eligible || (disable && !reason) || !request || request.signal.aborted || writing.current) return;
    writing.current = true; busy(true);
    const result = await accountStatus(id, deadline.current, request.signal, { reason: reason || undefined, original: view, onSend: () => { sent.current = true; } }, kind);
    if (request.signal.aborted) return;
    if (typeof result === "string") { show(null); choose(""); busy(false); reject(result); }
    else finish(recover ? actionText.sent : unlock ? actionText.unlocked : actionText.done);
  }
  return <section className="applications-card application-editor" aria-labelledby="account-action-title" aria-busy={!problem && (!view || saving)}>
    <h2 ref={heading} tabIndex={-1} id="account-action-title">{recover ? actionText.recover : unlock ? actionText.unlock : actionText.disable}</h2>
    {problem ? <p role="alert">{problem}</p> : view ? <>
      <p id="account-target"><bdi>{view.userName}</bdi> · <span className="application-client-id">{id}</span></p>
      {eligible ? <form className="application-editor-form" onSubmit={event => { event.preventDefault(); void confirm(); }}>
        {recover ? <p id="account-effect">{actionText.recoveryEffect}</p> : unlock ? <p id="account-effect">{actionText.unlockEffect}</p> : <><p id="account-effect">{actionText.disableEffect}</p>
        <label htmlFor="disable-reason">{actionText.reason}</label>
        <select id="disable-reason" required disabled={saving} value={reason} onChange={event => {
          const next = event.target.value; choose(next === "offboarding" || next === "security" ? next : "");
        }}><option value="">{actionText.choose}</option><option value="offboarding">{actionText.offboarding}</option><option value="security">{actionText.security}</option></select></>}
        <div className="actions"><Button type="submit" aria-describedby="account-target account-effect" disabled={(disable && !reason) || saving}>{recover ? (saving ? actionText.requesting : actionText.confirmRequest) : unlock ? (saving ? actionText.unlocking : actionText.confirmUnlock) : (saving ? actionText.disabling : actionText.confirmDisable)}</Button>
          <Button secondary type="button" disabled={saving} onClick={() => finish()}>{recover ? actionText.cancelRequest : unlock ? actionText.cancelUnlock : actionText.cancelDisable}</Button></div>
      </form> : <p role="status">{!view.enabled ? actionText.disabled : actionText.noLock}</p>}
    </> : <p role="status">{actionText.loading}</p>}
    {problem && <Button onClick={() => reload(value => value + 1)}>{actionText.reload}</Button>}
    {(!eligible || problem) && <Button secondary onClick={() => finish()}>{actionText.back}</Button>}
  </section>;
}
