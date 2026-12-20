import { eligible, uncertain } from "./evaluation";
import { Confirmation } from "./Confirmation";
import { links } from "./investigation";
import { useEffect, useRef, useState } from "react";
import { identifier } from "../Audit/client";
import { Filters, History, stamp } from "./Inspection";
import { Button } from "../../Components/Button";
import type { SessionState } from "../Session/observation";
import { type Item, type Page, type Query, read, unavailable } from "./client";

export function Dashboard({ session, check }: { session: SessionState; check: () => void }) {
  if (session.kind !== "authenticated") return <section className="applications-card">
    {session.kind === "loading" ? <p role="status">Checking session…</p> : session.kind === "unavailable" ?
      <Button onClick={check}>Retry session check</Button> : <Button asChild><a href="/bff/login">Sign in to inspect applications</a></Button>}
  </section>;
  return <Results key={session.subject} expires={session.expires} />;
}

const open = (item: Item) => item.issues.filter(issue => issue.resolvedAt === null).length;

function status(item: Item) {
  const count = open(item);
  if (item.retired) return "Retired";
  if (item.completedAt === null) return "Not checked";
  return count === 0 ? "No open findings" : count === 1 ? "1 open finding" : count + " open findings";
}

function Results({ expires }: { expires: number }) {
  const workspace = useRef<HTMLElement>(null);
  const heading = useRef<HTMLHeadingElement>(null);
  const [notice, setNotice] = useState("");
  const [draft, setDraft] = useState("");
  const [{ query, cursors }, search] = useState<{ query: Query; cursors: string[] }>({ query: {}, cursors: [] });
  function edit(message: string) {
    setResult(undefined);
    setDraft(message);
    setNotice("");
  }
  function load(next: Query, positions: string[] = []) {
    heading.current?.focus();
    if (next.application && !identifier(next.application)) {
      edit("Enter a nonzero application ID with hyphens, or leave it blank.");
      return;
    }
    edit("");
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
    setNotice("Check completed.");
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
      setResult(pending ? uncertain : "Results expired. Refresh to check access.");
    }
    const timer = window.setTimeout(expire, Math.max(0, deadline - Date.now()));
    document.addEventListener("visibilitychange", expire);
    return () => {
      window.clearTimeout(timer);
      document.removeEventListener("visibilitychange", expire);
    };
  }, [deadline, page]);

  return <section ref={workspace} className="applications-card health">
    <Filters apply={load} edit={() => edit("Apply filters to update the results.")} />
    <div className="health-line"><h2 tabIndex={-1} ref={heading}>Application checks</h2>
      <Button secondary disabled={!result} onClick={() => load(query, cursors)}>Refresh</Button></div>
    {notice && <p role="status">{notice}</p>}
    {draft ? <p role="status">{draft}</p> : !result ? <p role="status">Loading checks…</p> : typeof result === "string" ? <p role="alert">{result}</p> :
      <Overview page={result} deadline={deadline} finish={finish} />}
    {page && (page.nextCursor || cursors.length > 0) && <nav className="actions" aria-label="Health results">
      <Button secondary disabled={!cursors.length} onClick={() => load(query, cursors.slice(0, -1))}>Previous page</Button>
      <span>Page {cursors.length + 1}</span>
      <Button secondary disabled={!page.nextCursor} onClick={() => load(query, [...cursors, page.nextCursor!])}>Next page</Button>
    </nav>}
  </section>;
}

function Overview({ page, deadline, finish }: { page: Page; deadline: number; finish: (message: string | null) => void }) {
  const active = page.items.filter(item => !item.retired);
  const counts = [
    ["Applications", page.items.length],
    ["Open findings", active.reduce((sum, item) => sum + open(item), 0)],
    ["Not checked", active.filter(item => item.completedAt === null).length],
    ["Interrupted", active.filter(item => item.leaseUntil !== null && item.leaseUntil <= page.observedAt).length]
  ];
  return <>
    <p role="status">On this page · {stamp(page.observedAt)}</p>
    <dl className="health-counts">{counts.map(([label, count]) => <div key={label}><dt>{label}</dt><dd>{count}</dd></div>)}</dl>
    {page.items.length === 0 && <p>No applications found.</p>}
    <ul>{page.items.map(item => <li key={item.applicationId}>
      <div className="health-line"><h3>{item.applicationId}</h3><strong>{status(item)}</strong></div>
      {item.completedAt !== null && <p>Last checked {stamp(item.completedAt)}</p>}
      {!item.retired && item.leaseUntil !== null && <p>{item.leaseUntil > page.observedAt ? "Check in progress" : "Check interrupted"} · Attempt {item.attempts}</p>}
      {!item.retired && item.dueAt !== null && <p>{item.dueAt <= page.observedAt ? "Due since" : "Next eligible check"} {stamp(item.dueAt)}</p>}
      <History issues={item.issues} />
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
    {application && <a className="text-link" href={application} aria-label={"View application " + item.applicationId}>View application</a>}
    {audit && <a className="text-link" href={audit} aria-label={"View audit history for " + item.applicationId}>View audit history</a>}
  </>;
}
