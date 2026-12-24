import { access, viewNames } from "./english";
import { useEffect, useRef, useState } from "react";
import { AccessFilters, SubjectSearch } from "./AccessFilters";
import { SubjectPanel } from "./SubjectPanel";
import { Button } from "../../Components/Button";
import type { SessionState } from "../Session/observation";
import { read, revoke, routes, type Page, type Query, type Reason, type View } from "./client";

function kind(value: string) {
  return value === "permanent" ? access.permanent : value === "ad-hoc" ? access.individual : value;
}

export function AccessWorkspace({ session, check }: { session: SessionState; check: () => void }) {
  const [view, setView] = useState<View>("authorizations");
  if (session.kind !== "authenticated") return <section className="applications-card">
    {session.kind === "loading" ? <p role="status">{access.checking}</p> : session.kind === "unavailable" ?
      <Button onClick={check}>{access.retry}</Button> : <Button asChild><a href="/bff/login">{access.signIn}</a></Button>}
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
  const restore = useRef<string | null>(null);
  const focus = useRef<HTMLHeadingElement>(null);
  const pending = useRef<AbortController | null>(null);
  const local = view === "sessions", grants = view === "authorizations";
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
    }).catch(() => { if (!abort.signal.aborted) setError(access.unavailable); });
    return () => { abort.abort(); pending.current?.abort(); };
  }, [view, query]);
  useEffect(() => {
    const timer = window.setTimeout(() => {
      pending.current?.abort(); setPage(undefined); select(undefined); setError(pending.current ? access.unknown : access.expired);
    }, Math.max(0, deadline - Date.now()));
    return () => window.clearTimeout(timer);
  }, [deadline]);
  useEffect(() => {
    const trigger = restore.current && document.getElementById(restore.current);
    (trigger || focus.current)?.focus();
    restore.current = null;
  }, [selected, query]);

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
    <h2 tabIndex={-1} ref={focus}>{access.revokeHeading}</h2>
    <p className="access-detail" id="authorization-target">{chosen.client} · {chosen.subject} · {kind(chosen.kind)} · {chosen.createdAt}<br />{access.identifier} {selected}</p>
    <p id="authorization-effect">{access.effect}</p>
    {busy && <p role="status">{access.sending}</p>}
    <form className="application-filters" onSubmit={event => {
      event.preventDefault(); void submit(new FormData(event.currentTarget).get("reason") as Reason);
    }}>
      <div><label htmlFor="reason">{access.reason}</label><select id="reason" name="reason" disabled={busy} required defaultValue="">
        <option value="" disabled>{access.choose}</option><option value="account-request">{access.request}</option>
        <option value="security-review">{access.security}</option>
      </select></div>
      <Button type="submit" aria-describedby="authorization-target authorization-effect" disabled={busy}>{access.confirm}</Button>
      <Button type="button" secondary disabled={busy} onClick={() => { restore.current = "revoke-" + selected; select(undefined); }}>{access.cancel}</Button>
    </form>
  </section>;

  return <section className="applications-card" aria-labelledby="access-heading">
    <div className="actions">{(Object.keys(routes) as View[]).map(label =>
      <Button key={label} secondary={label !== view} aria-pressed={label === view} onClick={() => change(label)}>{viewNames[label]}</Button>)}</div>
    <h2 className="access-detail" id="access-heading" tabIndex={-1} ref={focus}>{viewNames[view]}</h2>
    <p>{local ? access.sessions :
      access.managed}</p>
    <AccessFilters local={local} query={query} reload={reload} />
    {grants && <SubjectSearch review={review} />}
    <div role="status" aria-atomic="true">{notice && <p>{notice}</p>}
      <p>{error || (!page ? access.loading : page.items.length ? access.newest + page.items.length + access.shown : access.empty)}</p>
    </div>
    {!!page?.items.length && <div className="application-table-scroll" role="region" aria-label={viewNames[view] + access.results} tabIndex={0}>
      <table className="application-table" aria-label={viewNames[view]}><thead><tr><th>{access.user}</th>{!local && <th>{access.client}</th>}
        {grants && <th>{access.authorization}</th>}<th>{access.type}</th><th>{access.status}</th><th>{access.created}</th>{grants ? <th>{access.action}</th> : <th>{access.ends}</th>}</tr></thead>
        <tbody>{page.items.map((row, index) => <tr key={row.authorizationId ?? index} id={"item-" + index}>
          <td>{row.subject ?? "—"}</td>{!local && <td>{row.client}</td>}{grants && <td>{row.authorizationId}</td>}<td>{kind(row.kind)}</td><td>{row.status}</td>
          <td>{row.createdAt.slice(0, 19).replace("T", " ")}</td>
          <td>{grants ? <div className="actions">{row.subject &&
            <Button secondary aria-describedby={"item-" + index} onClick={() => review(row.subject!)}>{access.reviewUser}</Button>}
            {row.authorizationId && row.status !== "revoked" &&
            <Button secondary id={"revoke-" + row.authorizationId} aria-describedby={"item-" + index} onClick={() => { setNotice(""); select(row.authorizationId!); }}>{access.revoke}</Button>}</div> :
            row.endsAt?.slice(0, 19).replace("T", " ") ?? "—"}</td>
        </tr>)}</tbody></table></div>}
    <div className="actions">
      <Button secondary onClick={() => reload({ ...query, cursor: undefined })}>{access.refresh}</Button>
      {page?.nextCursor && <Button onClick={() => reload({ ...query, cursor: page.nextCursor! })}>{access.next}</Button>}
    </div>
  </section>;
}
