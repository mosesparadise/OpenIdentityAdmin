import { SessionNotice } from "../Session/SessionNotice";
import { useLayoutEffect, useRef, useState } from "react";
import { Button } from "../../Components/Button";
import type { SessionState } from "../Session/observation";
import type { Kind } from "./input";
import { useCatalogue } from "./useCatalogue";
import { CatalogueForm } from "./CatalogueForm";
import { CatalogueList } from "./CatalogueList";
import { entries, labels, fields, failures, problems, workspace as text } from "./english";
/** Presents actual catalogue operations and durable deletion status without treating admission as completed deletion. */
export function CatalogueWorkspace({ kind, session, check }: { kind: Kind; session: SessionState; check: () => void }) {
  const { state, owner, reload } = useCatalogue(kind, session), heading = useRef<HTMLHeadingElement>(null);
  const [confirmed, setConfirmed] = useState(false);
  const entry = entries[kind];
  const checkStatus = async (control: HTMLButtonElement) => {
    const current = owner.current, applied = await current?.refresh();
    if (applied && current === owner.current && (document.activeElement === control || !control.isConnected && document.activeElement === document.body)) heading.current?.focus();
  };
  useLayoutEffect(() => { heading.current?.focus(); setConfirmed(false); }, [state.kind]);
  if (session.kind !== "authenticated") return <SessionNotice session={session} check={check} labels={text} prompt={entry.signIn} guidance={text.access} />;
  const title = state.kind === "form" ? (state.base ? entry.edit : entry.create) : state.kind === "details" ? entry.details :
    state.kind === "confirm" ? entry.confirm : state.kind === "job" ? state.job.state === "succeeded" ? text.complete : state.job.state === "queued" ? text.queued : text.stopped :
      state.kind === "working" ? text.working : state.kind === "loading" ? text.loading : state.kind === "problem" ? text.review : entry.title;
  const saved = state.kind === "details" && state.saved;
  return <section className="applications-card application-editor" aria-labelledby="catalogue-heading" aria-busy={state.kind === "loading" || state.kind === "working"}>
    <div role="status" aria-live="polite" aria-atomic="true">
      <h2 id="catalogue-heading" tabIndex={-1} ref={heading} aria-describedby={saved ? "catalogue-saved" : undefined}>{title}</h2>
      {saved && <p id="catalogue-saved">{entry.saved}</p>}
    </div>
    {state.kind === "list" && <CatalogueList kind={kind} page={state.page} search={state.search} reload={reload}
      create={() => owner.current?.form()} view={id => { void owner.current?.details(id); }} />}
    {state.kind === "form" && <CatalogueForm kind={kind} base={state.base} audiences={state.audiences} choicesSearch={state.choicesSearch} choicesError={state.choicesError} searchAudiences={value => { void owner.current?.choices(value); }} submit={value => owner.current?.save(value) ?? Promise.resolve({})} cancel={() => reload()} />}
    {state.kind === "details" && <>
      <dl className="catalogue-details"><dt>{labels.displayName}</dt><dd>{state.details.displayName}</dd><dt>{labels.name}</dt><dd>{"name" in state.details ? state.details.name : state.details.resource}</dd><dt>{text.status}</dt><dd>{state.details.enabled ? labels.enabled : text.disabled}</dd>
        {"owner" in state.details ? <><dt>{text.owner}</dt><dd>{state.details.owner}</dd></> : <><dt>{labels.kind}</dt><dd>{state.details.kind === "api" ? fields.api : fields.identity}</dd><dt>{labels.consentText}</dt><dd>{state.details.consentText}</dd><dt>{labels.audienceId}</dt><dd>{state.details.resource ?? text.none}</dd><dt>{labels.disclosure}</dt><dd>{state.details.disclosure === "email" ? text.email : text.none}</dd></>}
        <dt>{text.references}</dt><dd>{state.details.referenced ? text.referenced : text.unused}</dd></dl>
      <div className="actions"><Button onClick={() => owner.current?.form(true)}>{entry.edit}</Button><Button secondary disabled={state.details.referenced} onClick={() => owner.current?.confirm()}>{entry.remove}</Button></div>
    </>}
    {state.kind === "confirm" && <form onSubmit={event => { event.preventDefault(); void owner.current?.remove(confirmed); }}>
      <p id="catalogue-delete-target">{text.target} <strong><bdi>{state.details.displayName}</bdi></strong> · <bdi className="application-client-id">{"name" in state.details ? state.details.name : state.details.resource}</bdi></p>
      <p id="catalogue-delete-policy">{text.condition}</p>
      <label className="catalogue-check"><input type="checkbox" checked={confirmed} aria-describedby="catalogue-delete-target catalogue-delete-policy"
        onChange={event => setConfirmed(event.target.checked)} required /> {entry.approve}</label>
      <div className="actions"><Button type="submit" disabled={!confirmed}>{text.confirm}</Button></div>
    </form>}
    {state.kind === "job" && <><p>{state.job.state === "succeeded" ? text.deleted : state.job.state === "queued" ? text.accepted : failures[state.job.failure]}</p>
      {state.job.state === "queued" && <Button secondary onClick={event => { void checkStatus(event.currentTarget); }}>{text.check}</Button>}</>}
    {state.kind === "problem" && <div role="alert"><p>{problems[state.reason]}</p>
      {state.uncertain && <p>{text.uncertain}</p>}
      {state.recoverable && <><p id="catalogue-replay">{text.replay}</p>
        <Button secondary aria-describedby="catalogue-replay" onClick={() => { void owner.current?.recover(); }}>{text.recover}</Button></>}
      {state.job && <Button secondary onClick={event => { void checkStatus(event.currentTarget); }}>{text.check}</Button>}
      <a className="text-link" href="/bff/login">{text.again}</a></div>}
    {(state.kind === "loading" || state.kind === "working") && <p>{state.kind === "working" ? text.sending : text.reading}</p>}
    {state.kind !== "list" && state.kind !== "form" && <div className="actions"><Button secondary onClick={() => reload()}>{entry.back}</Button></div>}
  </section>;
}
