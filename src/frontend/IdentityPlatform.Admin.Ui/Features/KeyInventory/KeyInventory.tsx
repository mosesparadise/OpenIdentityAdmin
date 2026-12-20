import { useEffect, useState } from "react";
import { Button } from "../../Components/Button";
import type { SessionState } from "../Session/observation";
import { type Entry, type Report, purposes, read, states, unavailable } from "./client";

export function KeyInventory({ session, check }: { session: SessionState; check: () => void }) {
  if (session.kind !== "authenticated") return <section className="applications-card">
    {session.kind === "loading" ? <p role="status">Checking session…</p> : session.kind === "unavailable" ?
      <Button onClick={check}>Retry session check</Button> : <Button asChild><a href="/bff/login">Sign in to inspect certificates</a></Button>}
  </section>;
  return <Observation key={session.subject} expires={session.expires} />;
}

function Stamp({ at }: { at: number }) {
  const iso = new Date(at * 1000).toISOString();
  return <time dateTime={iso}>{iso.slice(0, 10)} {iso.slice(11, 19)} UTC</time>;
}

function CertificateRow({ entry }: { entry: Entry }) {
  const c = entry.certificate;
  return <li>
    <div className="health-line"><h3>{purposes[c.purpose]} · {c.role}</h3><strong>{states[entry.validity]}</strong></div>
    <p>Valid from <Stamp at={c.notBefore} /> until <Stamp at={c.notAfter} /></p>
    <details className="health-history">
      <summary>SHA-256 fingerprints<span className="sr-only"> for {purposes[c.purpose]} {c.role} {c.certificateSha256.slice(0, 8)}</span></summary>
      <dl><dt>Certificate</dt><dd><code>{c.certificateSha256}</code></dd>
        <dt>Public key (SPKI)</dt><dd><code>{c.keySha256}</code></dd></dl>
    </details>
  </li>;
}

function Observation({ expires }: { expires: number }) {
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
  }, [expires]);
  useEffect(() => {
    if (!report) return;
    function expire() {
      if (Date.now() >= deadline) setResult("This observation expired. Refresh to check access.");
    }
    const timer = window.setTimeout(expire, Math.max(0, deadline - Date.now()));
    document.addEventListener("visibilitychange", expire);
    return () => {
      window.clearTimeout(timer);
      document.removeEventListener("visibilitychange", expire);
    };
  }, [deadline, report]);

  return <section className="applications-card health inventory">
    <h2>Issuer certificates</h2>
    {!result ? <p role="status">Loading inventory…</p> : typeof result === "string" ? <p role="alert">{result}</p> : <>
      <p>One reporting instance · Captured <Stamp at={result.capturedAt} /> · Checked <Stamp at={result.observedAt} /></p>
      <ul aria-label="Issuer certificates">{result.items.map(entry =>
        <CertificateRow key={entry.certificate.certificateSha256} entry={entry} />)}</ul>
    </>}
  </section>;
}
