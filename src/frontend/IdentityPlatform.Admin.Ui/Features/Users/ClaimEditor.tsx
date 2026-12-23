import { claims } from "./english";
import { useLayoutEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { Button } from "../../Components/Button";
import { bindLifecycle } from "../Applications/Editor/lifecycle";
import { assignmentLimit, containsClaim, loadClaims, unknownAssignment, type Claim, type ClaimView } from "./claims";

export function ClaimEditor({ id, expires, finish }: { id: string; expires: number; finish(): void }) {
  const [view, show] = useState<ClaimView | null>(null);
  const [problem, reject] = useState("");
  const [notice, announce] = useState("");
  const [revision, reload] = useState(0);
  const [saving, busy] = useState(false);
  const owner = useRef<AbortController | null>(null);
  const writing = useRef(false);
  const sent = useRef(false);
  const heading = useRef<HTMLHeadingElement>(null);
  const deadline = useRef(expires);
  const timer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);

  function clear(message: string) {
    owner.current?.abort(); clearTimeout(timer.current);
    show(null); busy(false); announce(""); reject(message);
  }
  function checkDeadline() {
    if (Date.now() >= deadline.current) clear(sent.current ? unknownAssignment : claims.expired);
  }
  function display(next: ClaimView) {
    deadline.current = Math.min(expires, next.expires);
    clearTimeout(timer.current);
    timer.current = setTimeout(checkDeadline, Math.max(0, deadline.current - Date.now()));
    sent.current = false; writing.current = false; busy(false); show(next);
  }
  useLayoutEffect(() => {
    const request = owner.current = new AbortController();
    deadline.current = expires; writing.current = false; sent.current = false;
    show(null); busy(false); reject(""); announce("");
    const unbind = bindLifecycle({ suspend: () => clear(sent.current ? unknownAssignment : claims.cleared), checkDeadline },
      window, document, flushSync);
    timer.current = setTimeout(checkDeadline, Math.max(0, expires - Date.now()));
    void loadClaims(id, expires, request.signal).then(result => {
      if (request.signal.aborted) return;
      if (typeof result === "string") clear(result); else display(result);
    });
    return () => { unbind(); request.abort(); clearTimeout(timer.current); };
  }, [id, expires, revision]);
  useLayoutEffect(() => { heading.current?.focus(); }, [view, problem]);

  async function assign(claim: Claim) {
    const request = owner.current;
    if (!view || !request || request.signal.aborted || writing.current) return;
    writing.current = true; busy(true); announce("");
    const result = await loadClaims(id, deadline.current, request.signal, { original: view, claim, onSend: () => { sent.current = true; } });
    if (request.signal.aborted) return;
    if (typeof result === "string") clear(result);
    else { display(result); announce(claims.added); }
  }

  return <section className="applications-card application-editor" aria-labelledby="claims-title" aria-busy={!problem && (!view || saving)}>
    <h2 ref={heading} tabIndex={-1} id="claims-title">{claims.heading}</h2>
    {problem ? <p role="alert">{problem}</p> : view ? <>
      <p id="claim-target">{view.userName} · <span className="application-client-id">{id}</span></p>
      <div role="status">{notice}</div>
      {view.assignments.length ? <ul aria-label={claims.assigned}>{view.assignments.map(pair =>
        <li key={JSON.stringify([pair.type, pair.value])}>{pair.type} · {pair.value}</li>)}</ul> : <p>{claims.empty}</p>}
      {view.options.length === 0 ? <p>{claims.unconfigured}</p> : view.assignments.length >= assignmentLimit ?
        <p>{claims.limit}</p> :
        <ClaimForm key={view.tag} view={view} saving={saving} assign={assign} />}
    </> : <p role="status">{claims.loading}</p>}
    <div className="actions">
      {problem && <Button onClick={() => reload(value => value + 1)}>{claims.reload}</Button>}
      <Button secondary disabled={saving} onClick={() => finish()}>{claims.back}</Button>
    </div>
  </section>;
}

/** Selecting a type clears its value. A separate keyboard-accessible review owns the exact pair until cancellation or confirmation. */
function ClaimForm({ view, saving, assign }: { view: ClaimView; saving: boolean; assign(claim: Claim): Promise<void> }) {
  const [type, chooseType] = useState("");
  const [value, chooseValue] = useState("");
  const [review, setReview] = useState<Claim | null>(null);
  const cancel = useRef<HTMLButtonElement>(null);
  const trigger = useRef<HTMLButtonElement>(null);
  const restore = useRef(false);
  const values = view.options.find(option => option.type === type)?.values ?? [];
  const exhausted = !!type && values.every(value => containsClaim(view.assignments, { type, value }));
  const eligible = values.includes(value) && !containsClaim(view.assignments, { type, value });
  useLayoutEffect(() => {
    if (review) cancel.current?.focus();
    else if (restore.current) { restore.current = false; trigger.current?.focus(); }
  }, [review]);
  if (review) return <div role="group" aria-labelledby="claim-review">
    <p id="claim-review">{claims.assign} {review.type} · {review.value} {claims.to} {view.userName}?</p>
    <div className="actions">
      <Button ref={cancel} secondary disabled={saving} onClick={() => { restore.current = true; setReview(null); }}>{claims.cancel}</Button>
      <Button aria-describedby="claim-review claim-target" disabled={saving} onClick={() => void assign(review)}>{saving ? claims.saving : claims.confirm}</Button>
    </div>
  </div>;
  return <form className="application-editor-form" onSubmit={event => {
    event.preventDefault(); if (eligible) setReview({ type, value });
  }}>
    <label htmlFor="claim-type">{claims.type}</label>
    <select id="claim-type" aria-describedby={exhausted ? "claim-limit" : undefined} value={type} onChange={event => { chooseType(event.target.value); chooseValue(""); }} required>
      <option value="">{claims.chooseType}</option>{view.options.map(option => <option key={option.type}>{option.type}</option>)}
    </select>
    <label htmlFor="claim-value">{claims.value}</label>
    <p id="claim-limit" role="status">{exhausted && claims.exhausted}</p>
    <select id="claim-value" disabled={!type || exhausted} value={value} onChange={event => chooseValue(event.target.value)} required>
      <option value="">{claims.chooseValue}</option>{values.map(v =>
        <option key={v} value={v} disabled={containsClaim(view.assignments, { type, value: v })}>{v}</option>)}
    </select>
    <div className="actions"><Button ref={trigger} type="submit" disabled={!eligible}>{claims.review}</Button></div>
  </form>;
}
