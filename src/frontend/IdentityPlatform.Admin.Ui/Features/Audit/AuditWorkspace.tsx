import { target, clearTarget } from "../ConfigurationHealth/investigation";
import { useEffect, useRef, useState } from "react";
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

export function AuditWorkspace({ session, check }: { session: SessionState; check: () => void }) {
  if (session.kind !== "authenticated") return <section className="applications-card">
    {session.kind === "loading" ? <p role="status">Checking session…</p> : session.kind === "unavailable" ?
      <Button onClick={check}>Retry session check</Button> : <Button asChild><a href="/bff/login">Sign in to view audit history</a></Button>}
  </section>;
  return <Journals key={session.subject} expires={session.expires} />;
}

function Journals({ expires }: { expires: number }) {
  const [journal, select] = useState<Journal>();
  return <section className="applications-card audit">
    <div className="application-filters audit-filters"><div>
      <label htmlFor="journal">Audit journal</label>
      <select id="journal" value={journal ?? ""} onChange={event => {
        const value = event.target.value;
        select(value === "browser" || value === "ticket" ? value : undefined);
      }}>
        <option value="">Platform events</option>
        <option value="browser">Browser transitions</option>
        <option value="ticket">Session ticket mutations</option>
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

  function edit(message: string) {
    setResult(undefined);
    setDraft(message);
  }

  function load(query: Query, cursors: string[] = []) {
    if ((query.actor && !identifier(query.actor)) || (query.target && !identifier(query.target))) {
      edit("Enter a nonzero GUID for each ID or leave it blank.");
      heading.current?.focus();
      return;
    }
    setDraft("");
    setResult(undefined);
    setSearch({ query, cursors });
    heading.current?.focus();
  }
  useEffect(() => {
    if (draft) return;
    const controller = new AbortController();
    void read({ ...query, cursor: report ? undefined : cursors.at(-1) }, controller.signal).then(value => {
      if (!controller.signal.aborted && Date.now() < expires) setResult(value);
    }).catch(() => { if (!controller.signal.aborted) setResult("Audit history is unavailable."); });
    return () => controller.abort();
  }, [search, expires, draft]);
  useEffect(() => {
    const timer = window.setTimeout(() => setResult("Audit results expired. Search again to check access."), Math.max(0, deadline - Date.now()));
    return () => window.clearTimeout(timer);
  }, [deadline]);

  function discard(message: string) {
    setResult(message);
    heading.current?.focus();
  }

  function turn(positions: string[]) {
    if (page) load({ ...query, pageSize: undefined, from: page.from.slice(0, 19) + "Z", until: page.until.slice(0, 19) + "Z" }, positions);
  }
  return <>
    <h2>{journal === "browser" ? "Search browser transitions" : journal === "ticket" ? "Search session ticket mutations" : "Search platform events"}</h2>
    <p>Leave both dates blank for the last seven days, or choose up to 31 days. The end time is excluded.</p>
    {journal ? <p>Session history omits account and session IDs. Committed means the change was recorded, including a denied sign-in.</p> :
      <p id="audit-help">Use full IDs with hyphens, for example 12345678-1234-1234-1234-123456789abc.</p>}
    <form className="application-filters audit-filters" autoComplete="off"
      onChange={() => edit("Filters changed. Search to see matching events.")} onSubmit={event => {
      event.preventDefault(); load(filters(event.currentTarget, journal));
    }} onReset={() => load({ journal })}>
      <div><label htmlFor="from">From (UTC)</label><input type="datetime-local" step="1" name="from" id="from" /></div>
      <div><label htmlFor="until">Until (UTC)</label><input type="datetime-local" step="1" name="until" id="until" /></div>
      <div><label htmlFor="action">Action</label><select name="action" id="action"><option value="">All actions</option>
        {actions.map(action => <option key={action}>{action}</option>)}</select></div>
      <div><label htmlFor="outcome">Outcome</label><select name="outcome" id="outcome"><option value="">All outcomes</option>
        {outcomes.map(outcome => <option key={outcome}>{outcome}</option>)}</select></div>
      {!journal && <><div><label htmlFor="actor">Actor ID</label><input name="actor" id="actor" aria-describedby="audit-help" spellCheck={false} /></div>
      <div><label htmlFor="target">Target ID</label><input ref={targetInput} name="target" id="target" aria-describedby="audit-help" spellCheck={false} /></div></>}
      <div className="actions"><Button type="submit">Search</Button><Button type="reset" secondary>Clear filters</Button></div>
    </form>
    <h2 tabIndex={-1} ref={heading}>{report && !draft ? "Audit report" : "Events"}</h2>
    <p role="status">{draft || (typeof result === "string" ? result : !page ? "Loading events…" :
      (!page.items.length ? "No matching events" : !report ? "Page " + (cursors.length + 1) :
        page.nextCursor ? "Latest 100 matches. More events exist." : "All matches (" + page.items.length + ")") +
        " · " + stamp(page.from) + " to " + stamp(page.until) + " UTC")}</p>
    {!draft && result === signIn && <Button asChild><a href="/bff/login">Sign in again</a></Button>}
    {page && (report ? <AuditReport page={page} query={query} deadline={deadline} close={() => turn(cursors)} discard={discard} /> : <>
      {page.items.length > 0 && <div className="actions">
        <Button secondary onClick={() => load(reportQuery(query, page), cursors)}>Open report and export</Button>
      </div>}
      <AuditEvents rows={page.items} />
      <div className="actions">
        {cursors.length > 0 && <Button secondary onClick={() => turn(cursors.slice(0, -1))}>Previous page</Button>}
        {page.nextCursor && <Button onClick={() => turn([...cursors, page.nextCursor!])}>Next page</Button>}
      </div>
    </>)}
  </>;
}
