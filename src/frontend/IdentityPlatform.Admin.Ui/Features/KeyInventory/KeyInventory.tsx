import { inventory, purposes, roles, states } from "./english";
import { alerts, all, matching } from "./investigation";
import { useEffect, useRef, useState } from "react";
import { Button } from "../../Components/Button";
import type { SessionState } from "../Session/observation";
import { type Entry, type Report, read, unavailable } from "./client";

export function KeyInventory({ session, check }: { session: SessionState; check: () => void }) {
  if (session.kind !== "authenticated") return <section className="applications-card">
    {session.kind === "loading" ? <p role="status">{inventory.checking}</p> : session.kind === "unavailable" ?
      <Button onClick={check}>{inventory.retry}</Button> : <Button asChild><a href="/bff/login">{inventory.signIn}</a></Button>}
  </section>;
  return <Observation key={session.subject} expires={session.expires} />;
}

function Stamp({ at }: { at: number }) {
  const iso = new Date(at * 1000).toISOString();
  return <time dateTime={iso}>{iso.slice(0, 10)} {iso.slice(11, 19)} {inventory.utc}</time>;
}

function CertificateRow({ entry, position }: { entry: Entry; position: number }) {
  const c = entry.certificate;
  return <li>
    <div className="health-line"><h3>{purposes[c.purpose]} · {roles[c.role]}</h3><strong>{states[entry.validity]}</strong></div>
    <p>{inventory.validFrom} <Stamp at={c.notBefore} /> {inventory.until} <Stamp at={c.notAfter} /></p>
    <details className="health-history">
      <summary>{inventory.fingerprints}<span className="visually-hidden"> {inventory.for} {purposes[c.purpose]} {roles[c.role]} {inventory.number} {position}</span></summary>
      <dl><dt>{inventory.certificate}</dt><dd><code>{c.certificateSha256}</code></dd>
        <dt>{inventory.publicKey}</dt><dd><code>{c.keySha256}</code></dd></dl>
    </details>
  </li>;
}

function Observation({ expires }: { expires: number }) {
  const content = useRef<HTMLDivElement>(null);
  const heading = useRef<HTMLHeadingElement>(null);
  const [revision, reload] = useState(0);
  const [result, setResult] = useState<Report | string>();
  const report = typeof result === "object" ? result : undefined;
  const deadline = Math.min(expires, report ? Date.parse(report.expiresAt) : expires);
  useEffect(() => {
    const controller = new AbortController();
    setResult(undefined);
    void read(controller.signal).then(value => {
      if (!controller.signal.aborted && Date.now() < expires) setResult(value);
    }).catch(() => { if (!controller.signal.aborted) setResult(unavailable); });
    return () => controller.abort();
  }, [expires, revision]);
  useEffect(() => {
    if (!report) return;
    function expire() {
      if (Date.now() < deadline) return;
      if (content.current?.contains(document.activeElement)) heading.current?.focus();
      setResult(inventory.elapsed);
    }
    const timer = window.setTimeout(expire, Math.max(0, deadline - Date.now()));
    document.addEventListener("visibilitychange", expire);
    return () => {
      window.clearTimeout(timer);
      document.removeEventListener("visibilitychange", expire);
    };
  }, [deadline, report]);

  return <section className="applications-card health inventory">
    <div className="health-line"><h2 id="inventory-heading" ref={heading} tabIndex={-1}>{inventory.heading}</h2>
      <Button secondary disabled={!result} onClick={() => {
        heading.current?.focus();
        setResult(undefined);
        reload(value => value + 1);
      }}>{inventory.refresh}</Button>
    </div>
    {!result ? <p role="status">{inventory.loading}</p> : typeof result === "string" ? <>
      <p role="alert">{result}</p>
      {result === inventory.unauthenticated && <Button asChild><a href="/bff/login">{inventory.signIn}</a></Button>}
    </> : <div ref={content}>
      <p>{inventory.scope}</p>
      <p>{inventory.captured} <Stamp at={result.capturedAt} /> {inventory.checked} <Stamp at={result.observedAt} /></p>
      <Alerts items={result.items} observedAt={result.observedAt} />
      <Investigation items={result.items} />
    </div>}
  </section>;
}

function Alerts({ items, observedAt }: Pick<Report, "items" | "observedAt">) {
  const summary = alerts(items, observedAt);
  return <section aria-label={inventory.alerts}>
    <dl className="health-counts">
      <div><dt>{inventory.all}</dt><dd>{items.length}</dd></div>
      <div><dt>{inventory.expiring}</dt><dd>{summary.expiring}</dd></div>
      <div><dt>{inventory.expired}</dt><dd>{summary.expired}</dd></div>
    </dl>
    <p role="status"><strong>{summary.guidance}</strong></p>
    <p>{inventory.roles}</p>
  </section>;
}

function Investigation({ items }: { items: Entry[] }) {
  const [filters, setFilters] = useState(all);
  const rows = matching(items, filters);
  return <>
    <p id="inventory-filter-help">{inventory.filters}</p>
    <div className="application-filters" role="group" aria-labelledby="inventory-heading" aria-describedby="inventory-filter-help">
      <div><label htmlFor="purpose">{inventory.purpose}</label>
        <select id="purpose" value={filters.purpose} onChange={event => setFilters({ ...filters, purpose: event.target.value })}>
          <option value="">{inventory.allPurposes}</option>
          {Object.entries(purposes).map(([key, text]) => <option key={key} value={key}>{text}</option>)}
        </select></div>
      <div><label htmlFor="role">{inventory.role}</label>
        <select id="role" value={filters.role} onChange={event => setFilters({ ...filters, role: event.target.value })}>
          <option value="">{inventory.allRoles}</option>
          {Object.entries(roles).map(([key, label]) => <option key={key} value={key}>{label}</option>)}
        </select></div>
      <div><label htmlFor="validity">{inventory.validity}</label>
        <select id="validity" value={filters.validity} onChange={event => setFilters({ ...filters, validity: event.target.value })}>
          <option value="">{inventory.allStatuses}</option>
          {Object.entries(states).map(([key, text]) => <option key={key} value={key}>{text}</option>)}
        </select></div>
      <Button secondary onClick={() => setFilters(all)}>{inventory.clear}</Button>
    </div>
    <p id="inventory-count" role="status">{rows.length ?
      <>{inventory.showing} {rows.length} {inventory.of} {items.length} {inventory.certificates}</> : inventory.empty}</p>
    <ul aria-label={inventory.heading}>{rows.map(entry =>
      <CertificateRow key={entry.certificate.certificateSha256} entry={entry} position={items.indexOf(entry) + 1} />)}</ul>
  </>;
}
