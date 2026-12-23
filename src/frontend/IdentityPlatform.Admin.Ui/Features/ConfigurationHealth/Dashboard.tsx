import { dashboard, evaluationText, clientText } from "./english";
import { eligible, uncertain } from "./evaluation";
import { Confirmation } from "./Confirmation";
import { links } from "./investigation";
import { useEffect, useRef, useState } from "react";
import { Filters, History, stamp } from "./Inspection";
import { Button } from "../../Components/Button";
import type { SessionState } from "../Session/observation";
import { type Item, type Page, type Query, read, unavailable } from "./client";

export function Dashboard({ session, check }: { session: SessionState; check: () => void }) {
  if (session.kind !== "authenticated") return <section className="applications-card">
    {session.kind === "loading" ? <p role="status">{dashboard.checking}</p> : session.kind === "unavailable" ?
      <Button onClick={check}>{dashboard.retry}</Button> : <Button asChild><a href="/bff/login">{dashboard.signIn}</a></Button>}
  </section>;
  return <Results key={session.subject} expires={session.expires} />;
}

const open = (item: Item) => item.issues.filter(issue => issue.resolvedAt === null).length;

function status(item: Item) {
  const count = open(item);
  if (item.retired) return dashboard.retired;
  if (item.completedAt === null) return dashboard.unchecked;
  return count === 0 ? dashboard.clean : count === 1 ? dashboard.single : count + dashboard.multiple;
}

function Results({ expires }: { expires: number }) {
  const workspace = useRef<HTMLElement>(null);
  const heading = useRef<HTMLHeadingElement>(null);
  const [notice, setNotice] = useState("");
  const [draft, setDraft] = useState<"pending" | "invalid" | null>(null);
  const [{ query, cursors }, search] = useState<{ query: Query; cursors: string[] }>({ query: {}, cursors: [] });
  function edit(change: typeof draft) {
    setResult(undefined);
    setDraft(change);
    setNotice("");
  }
  function load(next: Query, positions: string[] = []) {
    heading.current?.focus();
    edit(null);
    search({ query: { ...next, cursor: positions.at(-1) }, cursors: positions });
  }
  function finish(message: string | null) {
    heading.current?.focus();
    if (message) {
      setNotice("");
      setResult(message);
      return;
    }
    load(query, cursors);
    setNotice(dashboard.completed);
  }
  const [result, setResult] = useState<Page | string>();
  const page = typeof result === "object" ? result : undefined;
  const deadline = Math.min(expires, page ? Date.parse(page.expiresAt) : expires);
  useEffect(() => {
    if (draft) return;
    const controller = new AbortController();
    setResult(undefined);
    void read(query, controller.signal).then(value => {
      if (!controller.signal.aborted && Date.now() < expires) setResult(value);
    }).catch(() => { if (!controller.signal.aborted) setResult(unavailable); });
    return () => controller.abort();
  }, [query, expires, draft]);
  useEffect(() => {
    if (!page) return;
    function expire() {
      if (Date.now() < deadline) return;
      const dialog = workspace.current?.querySelector<HTMLDialogElement>("dialog[open]");
      const pending = dialog?.getAttribute("aria-busy") === "true";
      dialog?.close();
      if (dialog) heading.current?.focus();
      setResult(pending ? uncertain : dashboard.expired);
    }
    const timer = window.setTimeout(expire, Math.max(0, deadline - Date.now()));
    document.addEventListener("visibilitychange", expire);
    return () => {
      window.clearTimeout(timer);
      document.removeEventListener("visibilitychange", expire);
    };
  }, [deadline, page]);

  return <section ref={workspace} className="applications-card health">
    <Filters apply={load} edit={invalid => edit(invalid ? "invalid" : "pending")} />
    <div className="health-line"><h2 id="health-results" tabIndex={-1} ref={heading}>{dashboard.heading}</h2>
      <Button aria-describedby="refresh-help" secondary disabled={!result} onClick={() => load(query, cursors)}>{dashboard.refresh}</Button></div>
    <p id="refresh-help">{dashboard.refreshHelp}</p>
    {notice && <p role="status">{notice}</p>}
    {draft ? draft === "pending" && <p role="status">{dashboard.changed}</p> : !result ? <p role="status">{dashboard.loading}</p> : typeof result === "string" ? <p role="alert">{result}</p> :
      <Overview page={result} deadline={deadline} finish={finish} />}
    {(result === evaluationText.expired || result === clientText.signIn) &&
      <Button asChild><a href="/bff/login">{dashboard.retrySignIn}</a></Button>}
    {page && (page.nextCursor || cursors.length > 0) && <nav className="actions" aria-label={dashboard.nav}>
      <Button secondary disabled={!cursors.length} onClick={() => load(query, cursors.slice(0, -1))}>{dashboard.previous}</Button>
      <span>{dashboard.page} {cursors.length + 1}</span>
      <Button secondary disabled={!page.nextCursor} onClick={() => load(query, [...cursors, page.nextCursor!])}>{dashboard.next}</Button>
    </nav>}
  </section>;
}

function Overview({ page, deadline, finish }: { page: Page; deadline: number; finish: (message: string | null) => void }) {
  const active = page.items.filter(item => !item.retired);
  const counts = [
    [dashboard.applications, page.items.length],
    [dashboard.findings, active.reduce((sum, item) => sum + open(item), 0)],
    [dashboard.unchecked, active.filter(item => item.completedAt === null).length],
    [dashboard.interruptions, active.filter(item => item.leaseUntil !== null && item.leaseUntil <= page.observedAt).length]
  ];
  return <>
    <p role="status">{dashboard.observed} {stamp(page.observedAt)}</p>
    <p>{dashboard.scope}</p>
    {!page.canEvaluate && <p>{dashboard.readOnly}</p>}
    <dl className="health-counts">{counts.map(([label, count]) => <div key={label}><dt>{label}</dt><dd>{count}</dd></div>)}</dl>
    {page.items.length === 0 && <p>{dashboard.empty} {dashboard.emptyHint}</p>}
    <ul>{page.items.map(item => <li key={item.applicationId}>
      <div className="health-line"><h3 id={"health-id-" + item.applicationId}>{item.applicationId}</h3><strong>{status(item)}</strong></div>
      {item.completedAt !== null && <p>{dashboard.last} {stamp(item.completedAt)}</p>}
      {!item.retired && item.leaseUntil !== null && <p>{item.leaseUntil > page.observedAt ? dashboard.running : dashboard.interrupted} {dashboard.attempt} {item.attempts}</p>}
      {!item.retired && item.dueAt !== null && <p>{item.dueAt <= page.observedAt ? dashboard.due : dashboard.nextCheck} {stamp(item.dueAt)}</p>}
      {item.retired && <p>{dashboard.historical}</p>}
      <History item={item} />
      <div className="actions">
        {eligible(page, item) && <Confirmation item={item} deadline={deadline} finish={finish} />}
        <Investigation page={page} item={item} />
      </div>
    </li>)}</ul>
  </>;
}

function Investigation({ page, item }: { page: Page; item: Item }) {
  const { application, audit } = links(page, item);
  if (!application && !audit) return null;
  return <>
    {application && <a className="text-link" href={application} aria-label={dashboard.applicationFor + item.applicationId}>{dashboard.application}</a>}
    {audit && <a className="text-link" href={audit} aria-label={dashboard.auditFor + item.applicationId}>{dashboard.audit}</a>}
  </>;
}
