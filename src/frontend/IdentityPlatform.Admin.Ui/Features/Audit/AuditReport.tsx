import { useLayoutEffect, useRef, useState } from "react";
import { Button } from "../../Components/Button";
import { type Page, type Query } from "./client";
import { counts, download, matching, type Entry, type Format, type Selection } from "./report";

export const stamp = (text: string) => text.replace(/(Z|\+00:00)$/u, "").replace("T", " ");

export function AuditEvents({ rows, trace }: { rows: Entry[]; trace?: (value: string) => void }) {
  function reference(value: string, label: string) {
    return <dd><code>{value}</code>{trace && <Button secondary aria-label={label + " " + value}
      onClick={() => trace(value)}>{label}</Button>}</dd>;
  }
  return <ol aria-label="Audit events">{rows.map((row, index) => <li key={index}>
    <div className="audit-summary"><h3>{row.action}</h3><span>{row.outcome}</span>
      <time dateTime={row.occurredAt}>{stamp(row.occurredAt)} UTC</time></div>
    <dl>
      <dt>Actor</dt><dd>{row.actorType} {row.actorId}</dd>
      <dt>Target</dt><dd>{row.targetType} {row.targetId}</dd>
      <dt>Correlation</dt>{reference(row.correlation, "Trace reference")}
      {row.relatedCorrelation && <><dt>Related</dt>{reference(row.relatedCorrelation, "Trace related reference")}</>}
    </dl>
  </li>)}</ol>;
}

type Props = {
  page: Page; query: Query; deadline: number;
  close: () => void; discard: (message: string) => void;
};

/** The report replaces the list so a failed download never leaves an older search page visible. */
export function AuditReport({ page, query, deadline, close, discard }: Props) {
  const [selection, select] = useState<Selection>();
  const [visible, show] = useState(10);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState("");
  const pending = useRef<AbortController | null>(null);
  const heading = useRef<HTMLHeadingElement>(null);
  const rows = matching(page.items, selection);
  const days = counts(page.items, "day");
  useLayoutEffect(() => () => pending.current?.abort(), []);

  function choose(value?: Selection, moveFocus = true) {
    pending.current?.abort();
    pending.current = null;
    setBusy(false);
    setNotice("");
    select(value);
    show(10);
    if (moveFocus) heading.current?.focus();
  }

  async function request(format: Format) {
    if (pending.current) return;
    const controller = new AbortController();
    pending.current = controller;
    setBusy(true);
    setNotice("Checking access and matching events…");
    try {
      const error = await download(page, query, selection, format, deadline, controller.signal);
      if (controller.signal.aborted) return;
      if (error) discard(error);
      else setNotice(format.toUpperCase() + " download requested.");
    } catch {
      if (!controller.signal.aborted) discard("Download unavailable. Search again to check access.");
    } finally {
      if (pending.current === controller) {
        pending.current = null;
        setBusy(false);
      }
    }
  }

  return <div className="audit-report">
    <div className="actions"><Button secondary onClick={close}>Back to events</Button></div>
    {page.items.length > 0 && <>
      <div className="application-filters audit-filters">
        {(["action", "outcome"] as const).map(by => <div key={by}>
          <label htmlFor={"report-" + by}>{by === "action" ? "Events by action" : "Events by outcome"}</label>
          <select id={"report-" + by} value={selection?.by === by ? selection.value : ""}
            onChange={event => choose(event.target.value ? { by, value: event.target.value } : undefined, false)}>
            <option value="">All events ({page.items.length})</option>
            {counts(page.items, by).map(([value, count]) =>
              <option key={value} value={value}>{value} ({count})</option>)}
          </select>
        </div>)}
      </div>
      <h3>Activity by UTC date</h3>
      <p>Counts cover the report only. Choose one date, action, outcome or reference to narrow the selection.</p>
      <div className="audit-days">{days.map(([day, count]) =>
        <button key={day} aria-pressed={selection?.by === "day" && selection.value === day}
          onClick={() => choose({ by: "day", value: day })}>
          <time dateTime={day}>{day}</time><progress aria-hidden="true" value={count} max={page.items.length} />
          <strong>{count}</strong>
        </button>)}</div>
      <h3 ref={heading} tabIndex={-1} aria-live="polite">Selected events ({rows.length})</h3>
      {selection && <div className="audit-selection">
        <p>{selection.by === "reference" ? "Shared or linked reference" : selection.by === "day" ? "UTC date" :
          selection.by === "action" ? "Action" : "Outcome"} · {selection.value}</p>
        <Button secondary onClick={() => choose()}>Show all events</Button>
      </div>}
      <p id="download-scope">Downloads include all {rows.length} selected events, including any below the current view.
        Files may contain account IDs and remain after sign-out. Follow your storage and deletion policy.</p>
      <div className="actions">
        <Button disabled={busy} aria-describedby="download-scope" onClick={() => void request("json")}>Download JSON</Button>
        <Button secondary disabled={busy} aria-describedby="download-scope" onClick={() => void request("csv")}>Download CSV</Button>
      </div>
      <p role="status">{notice}</p>
      <AuditEvents rows={rows.slice(0, visible)} trace={value => choose({ by: "reference", value })} />
      {rows.length > visible && <Button secondary onClick={() => show(visible + 10)}>Show more events</Button>}
    </>}
  </div>;
}
