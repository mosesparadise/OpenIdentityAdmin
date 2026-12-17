import { useEffect, useRef, useState } from "react";
import { SubjectPanel } from "./SubjectPanel";
import { Button } from "../../Components/Button";
import type { SessionState } from "../Session/observation";
import { read, revoke, routes, type Page, type Query, type Reason, type View } from "./client";

function kind(value: string) {
  return value === "permanent" ? "Remembered consent" : value === "ad-hoc" ? "Individual grant" : value;
}

export function AccessWorkspace({ session, check }: { session: SessionState; check: () => void }) {
  const [view, setView] = useState<View>("Authorizations");
  if (session.kind !== "authenticated") return <section className="applications-card">
    {session.kind === "loading" ? <p role="status">Checking session…</p> : session.kind === "unavailable" ?
      <Button onClick={check}>Retry session check</Button> : <Button asChild><a href="/bff/login">Sign in to view access</a></Button>}
  </section>;
  return <Directory key={session.subject + "/" + view} view={view} change={setView} expires={session.expires} />;
}

function Directory({ view, change, expires }: { view: View; change: (view: View) => void; expires: number }) {
  const [query, setQuery] = useState<Query>({});
  const [page, setPage] = useState<Page>();
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [busy, setBusy] = useState(false);
  const [subject, review] = useState<string>();
  const [selected, select] = useState<string>();
  const focus = useRef<HTMLHeadingElement>(null);
  const pending = useRef<AbortController | null>(null);
  const local = view === "Local sessions", grants = view === "Authorizations";
  const chosen = page?.items.find(row => row.authorizationId === selected);
  const deadline = Math.min(expires, page ? Date.parse(page.expiresAt) : expires);
  function reload(next: Query, message = "") {
    setPage(undefined); select(undefined); setNotice(message); setError(""); setQuery(next);
  }
  useEffect(() => {
    const abort = new AbortController();
    void read(view, query, abort.signal).then(value => {
      if (abort.signal.aborted) return;
      if (typeof value === "string") setError(value); else setPage(value);
    }).catch(() => { if (!abort.signal.aborted) setError("Access records are unavailable."); });
    return () => { abort.abort(); pending.current?.abort(); };
  }, [view, query]);
  useEffect(() => {
    const timer = window.setTimeout(() => {
      pending.current?.abort(); setPage(undefined); select(undefined); setError("These records expired. Refresh to check access again.");
    }, Math.max(0, deadline - Date.now()));
    return () => window.clearTimeout(timer);
  }, [deadline]);
  useEffect(() => { focus.current?.focus(); }, [selected, query]);

  async function submit(reason: Reason) {
    if (pending.current || !selected || Date.now() >= deadline) return;
    const controller = new AbortController();
    pending.current = controller; setBusy(true);
    const message = await revoke(selected, reason, deadline, controller.signal);
    pending.current = null; setBusy(false);
    if (!controller.signal.aborted) reload({ ...query, cursor: undefined }, message);
  }

  if (subject) return <SubjectPanel user={subject} expires={expires} close={() => {
    review(undefined); reload({ ...query, cursor: undefined });
  }} />;

  if (chosen) return <section className="applications-card" aria-busy={busy}>
    <h2 tabIndex={-1} ref={focus}>Revoke authorization</h2>
    <p className="access-detail">{chosen.client} · {chosen.subject} · {kind(chosen.kind)} · {chosen.createdAt}<br />Authorization ID · {selected}</p>
    <p>This ends linked tokens. Revoking remembered consent also ends grants issued under it. Applications may keep their own sessions.</p>
    <form className="application-filters" onSubmit={event => {
      event.preventDefault(); void submit(new FormData(event.currentTarget).get("reason") as Reason);
    }}>
      <div><label htmlFor="reason">Reason</label><select id="reason" name="reason" required defaultValue="">
        <option value="" disabled>Select a reason</option><option value="account-request">Account holder request</option>
        <option value="security-review">Security review</option>
      </select></div>
      <Button type="submit" disabled={busy}>Confirm revocation</Button>
      <Button type="button" secondary disabled={busy} onClick={() => select(undefined)}>Cancel</Button>
    </form>
  </section>;

  return <section className="applications-card" aria-labelledby="access-heading">
    <div className="actions">{(Object.keys(routes) as View[]).map(label =>
      <Button key={label} secondary={label !== view} aria-pressed={label === view} onClick={() => change(label)}>{label}</Button>)}</div>
    <h2 className="access-detail" id="access-heading" tabIndex={-1} ref={focus}>{view}</h2>
    <p>{local ? "Issuer sessions have no application binding. Open records may still be ineligible for sign-in." :
      "Managed applications only. Recorded status does not guarantee current access."}</p>
    <form key={JSON.stringify(query)} className="application-filters access-search" autoComplete="off" onSubmit={event => {
      event.preventDefault();
      const data = new FormData(event.currentTarget);
      const field = (key: string) => data.get(key)?.toString().trim() || undefined;
      const utc = (key: string) => field(key) ? field(key) + "T00:00:00Z" : undefined;
      reload({ user: field("user"), application: field("application"), status: field("status"), from: utc("from"), until: utc("until") });
    }}>
      <div><label htmlFor="user">User ID</label><input id="user" name="user" defaultValue={query.user} maxLength={450} /></div>
      {!local && <div><label htmlFor="application">Client ID</label><input id="application" name="application" defaultValue={query.application} maxLength={256} /></div>}
      <div><label htmlFor="status">Status</label><input id="status" name="status" defaultValue={query.status} placeholder={local ? "open" : "valid"} maxLength={256} /></div>
      <div><label htmlFor="from">From (UTC)</label><input id="from" type="date" name="from" defaultValue={query.from?.slice(0, 10)} /></div>
      <div><label htmlFor="until">Before (UTC)</label><input id="until" type="date" name="until" defaultValue={query.until?.slice(0, 10)} /></div>
      <Button type="submit">Apply filters</Button>
      <Button type="reset" secondary onClick={() => reload({})}>Reset</Button>
    </form>
    <p>Use exact values. For a date range, choose both dates up to 31 days apart.</p>
    {grants && <form className="application-filters" autoComplete="off" onSubmit={event => {
      event.preventDefault();
      const id = String(new FormData(event.currentTarget).get("subject"));
      if (id !== id.trim()) setNotice("Enter the exact user ID without leading or trailing spaces.");
      else review(id);
    }}>
      <div><label htmlFor="subject">User ID for grant review</label><input id="subject" name="subject" required maxLength={450} /></div>
      <Button secondary type="submit">Review all grants</Button>
    </form>}
    <div role="status" aria-atomic="true">{notice && <p>{notice}</p>}
      <p>{error || (!page ? "Loading…" : page.items.length ? "Newest first · " + page.items.length + " shown" : "No matching records")}</p>
    </div>
    {!!page?.items.length && <div className="application-table-scroll" role="region" aria-label={view + " results"} tabIndex={0}>
      <table className="application-table" aria-label={view}><thead><tr><th>User ID</th>{!local && <th>Client ID</th>}
        {grants && <th>Authorization ID</th>}<th>Type</th><th>Status</th><th>Created (UTC)</th>{grants ? <th>Action</th> : <th>Ends (UTC)</th>}</tr></thead>
        <tbody>{page.items.map((row, index) => <tr key={row.authorizationId ?? index} id={"item-" + index}>
          <td>{row.subject ?? "—"}</td>{!local && <td>{row.client}</td>}{grants && <td>{row.authorizationId}</td>}<td>{kind(row.kind)}</td><td>{row.status}</td>
          <td>{row.createdAt.slice(0, 19).replace("T", " ")}</td>
          <td>{grants ? <div className="actions">{row.subject &&
            <Button secondary aria-describedby={"item-" + index} onClick={() => review(row.subject!)}>Review user</Button>}
            {row.authorizationId && row.status !== "revoked" &&
            <Button secondary aria-describedby={"item-" + index} onClick={() => { setNotice(""); select(row.authorizationId!); }}>Revoke</Button>}</div> :
            row.endsAt?.slice(0, 19).replace("T", " ") ?? "—"}</td>
        </tr>)}</tbody></table></div>}
    <div className="actions">
      <Button secondary onClick={() => reload({ ...query, cursor: undefined })}>Refresh</Button>
      {page?.nextCursor && <Button onClick={() => reload({ ...query, cursor: page.nextCursor! })}>Next page</Button>}
    </div>
  </section>;
}
