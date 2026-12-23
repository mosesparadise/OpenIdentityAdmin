import { historyText } from "./english";
import { target, clearTarget } from "../ConfigurationHealth/investigation";
import { utc } from "../Applications/Editor/input";
import { useLayoutEffect, useEffect, useRef, useState } from "react";
import { AuditEvents, AuditReport, stamp } from "./AuditReport";
import { reportQuery } from "./report";
import { Button } from "../../Components/Button";
import type { SessionState } from "../Session/observation";
import { choices, type Journal, read, identifier, signIn, type Page, type Query } from "./client";

function instant(value: string) {
  return value ? value + (value.length === 16 ? ":00Z" : "Z") : undefined;
}

function filters(form: HTMLFormElement, journal: Journal): Query {
  const { actions, outcomes } = choices(journal);
  const data = new FormData(form);
  const value = (field: string) => String(data.get(field) ?? "").trim();
  return { journal, from: instant(value("from")), until: instant(value("until")),
    actor: value("actor").toLowerCase() || undefined, target: value("target").toLowerCase() || undefined,
    action: actions.find(action => action === value("action")), outcome: outcomes.find(outcome => outcome === value("outcome")) };
}

const maximumRange = 31 * 86_400_000;
type Invalid = "actor" | "target" | "from" | "until";

function firstInvalid(query: Query): Invalid | undefined {
  const { from, until, actor, target } = query;
  if (from || until) {
    if (!Number.isFinite(utc(from, true))) return "from";
    const span = utc(until, true) - utc(from, true);
    if (!(span > 0 && span <= maximumRange)) return "until";
  }
  if (actor && !identifier(actor)) return "actor";
  if (target && !identifier(target)) return "target";
}

export function AuditWorkspace({ session, check }: { session: SessionState; check: () => void }) {
  if (session.kind !== "authenticated") return <section className="applications-card">
    {session.kind === "loading" ? <p role="status">{historyText.checking}</p> : session.kind === "unavailable" ?
      <Button onClick={check}>{historyText.retry}</Button> : <Button asChild><a href="/bff/login">{historyText.signIn}</a></Button>}
  </section>;
  return <Journals key={session.subject} expires={session.expires} />;
}

function Journals({ expires }: { expires: number }) {
  const [journal, select] = useState<Journal>();
  return <section className="applications-card audit">
    <div className="application-filters audit-filters"><div>
      <label htmlFor="journal">{historyText.journal}</label>
      <select id="journal" value={journal ?? ""} onChange={event => {
        const value = event.target.value;
        select(value === "browser" || value === "ticket" ? value : undefined);
      }}>
        <option value="">{historyText.platform}</option>
        <option value="browser">{historyText.browser}</option>
        <option value="ticket">{historyText.tickets}</option>
      </select>
    </div></div>
    <History key={journal ?? "platform"} journal={journal} expires={expires} />
  </section>;
}

function History({ expires, journal }: { expires: number; journal: Journal }) {
  const { actions, outcomes } = choices(journal);
  const [initial] = useState(() => journal ? undefined : target(window.location.hash));
  const targetInput = useRef<HTMLInputElement>(null);
  useEffect(() => {
    if (initial && targetInput.current) {
      targetInput.current.value = initial;
      clearTarget();
    }
  }, [initial]);
  const [search, setSearch] = useState<{ query: Query; cursors: string[] }>({ query: { journal, target: initial }, cursors: [] });
  const [draft, setDraft] = useState("");
  const [result, setResult] = useState<Page | string>();
  const heading = useRef<HTMLHeadingElement>(null);
  const { query, cursors } = search;
  const report = query.pageSize !== undefined;
  const page = !draft && typeof result === "object" ? result : undefined;
  const deadline = Math.min(expires, page ? Date.parse(page.expiresAt) : expires);

  const [invalid, setInvalid] = useState<Invalid>();
  const focus = useRef(false);
  useLayoutEffect(() => {
    if (focus.current) heading.current?.focus();
    focus.current = false;
  }, [search, result]);
  const range = invalid === "from" || invalid === "until";
  function feedback(field: Invalid, help: string) {
    const error = field === invalid;
    return { "aria-invalid": error, "aria-describedby": error ? help + " audit-error" : help };
  }

  function edit(form: HTMLFormElement) {
    setResult(undefined);
    setDraft(historyText.changed);
    if (invalid) setInvalid(firstInvalid(filters(form, journal)));
  }

  function load(query: Query, cursors: string[] = []) {
    const field = firstInvalid(query);
    setInvalid(field);
    if (field) {
      setResult(undefined);
      setDraft(historyText.changed);
      document.getElementById(field)?.focus();
      return;
    }
    focus.current = true;
    setDraft("");
    setResult(undefined);
    setSearch({ query, cursors });
  }
  useEffect(() => {
    if (draft) return;
    const controller = new AbortController();
    void read({ ...query, cursor: report ? undefined : cursors.at(-1) }, controller.signal).then(value => {
      if (!controller.signal.aborted && Date.now() < expires) setResult(value);
    }).catch(() => { if (!controller.signal.aborted) setResult(historyText.unavailable); });
    return () => controller.abort();
  }, [search, expires, draft]);
  useEffect(() => {
    const timer = window.setTimeout(() => setResult(historyText.expired), Math.max(0, deadline - Date.now()));
    return () => window.clearTimeout(timer);
  }, [deadline]);

  function discard(message: string) {
    focus.current = true;
    setResult(message);
  }

  function turn(positions: string[]) {
    if (page) load({ ...query, pageSize: undefined, from: page.from.slice(0, 19) + "Z", until: page.until.slice(0, 19) + "Z" }, positions);
  }
  return <>
    <h2>{journal === "browser" ? historyText.searchBrowser : journal === "ticket" ? historyText.searchTicket : historyText.searchPlatform}</h2>
    <p id="audit-dates">{historyText.dates}</p>
    {journal ? <p>{historyText.sessions}</p> :
      <p id="audit-help">{historyText.ids}</p>}
    <form className="application-filters audit-filters" autoComplete="off"
      onChange={event => edit(event.currentTarget)} onSubmit={event => {
      event.preventDefault(); load(filters(event.currentTarget, journal));
    }} onReset={() => load({ journal })}>
      <div><label htmlFor="from">{historyText.from}</label><input type="datetime-local" step="1" name="from" id="from" {...feedback("from", "audit-dates")} /></div>
      <div><label htmlFor="until">{historyText.until}</label><input type="datetime-local" step="1" name="until" id="until" {...feedback("until", "audit-dates")} /></div>
      <div><label htmlFor="action">{historyText.action}</label><select name="action" id="action"><option value="">{historyText.actions}</option>
        {actions.map(action => <option key={action}>{action}</option>)}</select></div>
      <div><label htmlFor="outcome">{historyText.outcome}</label><select name="outcome" id="outcome"><option value="">{historyText.outcomes}</option>
        {outcomes.map(outcome => <option key={outcome}>{outcome}</option>)}</select></div>
      {!journal && <><div><label htmlFor="actor">{historyText.actor}</label><input name="actor" id="actor" {...feedback("actor", "audit-help")} spellCheck={false} /></div>
      <div><label htmlFor="target">{historyText.target}</label><input ref={targetInput} name="target" id="target" {...feedback("target", "audit-help")} spellCheck={false} /></div></>}
      <div className="actions"><Button type="submit">{historyText.search}</Button><Button type="reset" secondary>{historyText.clear}</Button></div>
    </form>
    {invalid && <p role="alert" id="audit-error">{range ? historyText.range : historyText.invalid}</p>}
    <h2 id="audit-results" aria-describedby="audit-status" tabIndex={-1} ref={heading}>{report && !draft ? historyText.report : historyText.events}</h2>
    <p id="audit-status" role="status">{invalid ? null : draft || (typeof result === "string" ? result : !page ? historyText.loading :
      (!page.items.length ? historyText.empty : !report ? historyText.page + (cursors.length + 1) :
        page.nextCursor ? historyText.limit : historyText.matches + page.items.length + ")") +
        " · " + stamp(page.from) + historyText.to + stamp(page.until) + historyText.utc)}</p>
    {!draft && result === signIn && <Button asChild><a href="/bff/login">{historyText.signInAgain}</a></Button>}
    {page && (report ? <AuditReport page={page} query={query} deadline={deadline} close={() => turn(cursors)} discard={discard} /> : <>
      {page.items.length > 0 && <div className="actions">
        <p id="audit-report-help">{historyText.scope}</p>
        <Button secondary aria-describedby="audit-report-help" onClick={() => load(reportQuery(query, page), cursors)}>{historyText.open}</Button>
      </div>}
      <AuditEvents rows={page.items} />
      <div className="actions">
        {cursors.length > 0 && <Button secondary onClick={() => turn(cursors.slice(0, -1))}>{historyText.previous}</Button>}
        {page.nextCursor && <Button onClick={() => turn([...cursors, page.nextCursor!])}>{historyText.next}</Button>}
      </div>
    </>)}
  </>;
}
