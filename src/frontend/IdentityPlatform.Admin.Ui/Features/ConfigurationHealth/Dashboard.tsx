import { useEffect, useState } from "react";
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

export const stamp = (time: number) => new Date(time * 1000).toISOString().replace("T", " ").replace(".000Z", " UTC");
const open = (item: Item) => item.issues.filter(issue => issue.resolvedAt === null).length;

function status(item: Item) {
  const count = open(item);
  if (item.retired) return "Retired";
  if (item.completedAt === null) return "Not checked";
  return count === 0 ? "No open findings" : count === 1 ? "1 open finding" : count + " open findings";
}

function Results({ expires }: { expires: number }) {
  const [query, load] = useState<Query>({});
  const [result, setResult] = useState<Page | string>();
  const page = typeof result === "object" ? result : undefined;
  const deadline = Math.min(expires, page ? Date.parse(page.expiresAt) : expires);
  useEffect(() => {
    const controller = new AbortController();
    setResult(undefined);
    void read(query, controller.signal).then(value => {
      if (!controller.signal.aborted && Date.now() < expires) setResult(value);
    }).catch(() => { if (!controller.signal.aborted) setResult(unavailable); });
    return () => controller.abort();
  }, [query, expires]);
  useEffect(() => {
    if (!page) return;
    const timer = window.setTimeout(() => setResult("Results expired. Refresh to check access."), Math.max(0, deadline - Date.now()));
    return () => window.clearTimeout(timer);
  }, [deadline, page]);

  return <section className="applications-card health">
    <div className="health-line"><h2>Application checks</h2>
      <Button secondary disabled={!result} onClick={() => load({ ...query })}>Refresh</Button></div>
    {!result ? <p role="status">Loading checks…</p> : typeof result === "string" ? <p role="alert">{result}</p> :
      <Overview page={result} />}
  </section>;
}

function Overview({ page }: { page: Page }) {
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
    </li>)}</ul>
  </>;
}
