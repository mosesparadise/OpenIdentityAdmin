import { reportText } from "./english";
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
  return <ol aria-label={reportText.events}>{rows.map((row, index) => <li key={index}>
    <div className="audit-summary"><h3 id={"audit-event-" + index} tabIndex={-1}>{row.action}</h3><span>{row.outcome}</span>
      <time dateTime={row.occurredAt}>{stamp(row.occurredAt)} {reportText.utc}</time></div>
    <dl>
      <dt>{reportText.actor}</dt><dd>{row.actorType} {row.actorId}</dd>
      <dt>{reportText.target}</dt><dd>{row.targetType} {row.targetId}</dd>
      <dt>{reportText.correlation}</dt>{reference(row.correlation, reportText.trace)}
      {row.relatedCorrelation && <><dt>{reportText.related}</dt>{reference(row.relatedCorrelation, reportText.traceRelated)}</>}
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
  const batch = 10;
  const [visible, show] = useState(batch);
  const nextFocus = useRef<number | "summary" | null>(null);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState("");
  const pending = useRef<AbortController | null>(null);
  const heading = useRef<HTMLHeadingElement>(null);
  const rows = matching(page.items, selection);
  const days = counts(page.items, "day");
  useLayoutEffect(() => () => pending.current?.abort(), []);

  useLayoutEffect(() => {
    const index = nextFocus.current;
    if (index === "summary") heading.current?.focus();
    else if (index !== null) document.getElementById("audit-event-" + index)?.focus();
    nextFocus.current = null;
  }, [selection, visible]);

  function choose(value?: Selection, moveFocus = true) {
    pending.current?.abort();
    pending.current = null;
    setBusy(false);
    setNotice("");
    select(value);
    show(batch);
    nextFocus.current = moveFocus ? "summary" : null;
  }

  async function request(format: Format) {
    if (pending.current) return;
    const controller = new AbortController();
    pending.current = controller;
    setBusy(true);
    setNotice(reportText.checking);
    try {
      const error = await download(page, query, selection, format, deadline, controller.signal);
      if (controller.signal.aborted) return;
      if (error) discard(error);
      else setNotice(format.toUpperCase() + reportText.requested);
    } catch {
      if (!controller.signal.aborted) discard(reportText.failed);
    } finally {
      if (pending.current === controller) {
        pending.current = null;
        setBusy(false);
      }
    }
  }

  return <div className="audit-report">
    <div className="actions"><Button secondary onClick={close}>{reportText.back}</Button></div>
    {page.items.length > 0 && <>
      <div className="application-filters audit-filters">
        {(["action", "outcome"] as const).map(by => <div key={by}>
          <label htmlFor={"report-" + by}>{by === "action" ? reportText.actionFilter : reportText.outcomeFilter}</label>
          <select id={"report-" + by} value={selection?.by === by ? selection.value : ""}
            onChange={event => choose(event.target.value ? { by, value: event.target.value } : undefined, false)}>
            <option value="">{reportText.all}{page.items.length})</option>
            {counts(page.items, by).map(([value, count]) =>
              <option key={value} value={value}>{value} ({count})</option>)}
          </select>
        </div>)}
      </div>
      <h3>{reportText.days}</h3>
      <p>{reportText.help}</p>
      <div className="audit-days">{days.map(([day, count]) =>
        <button key={day} aria-pressed={selection?.by === "day" && selection.value === day}
          onClick={() => choose({ by: "day", value: day })}>
          <time dateTime={day}>{day}</time><progress aria-hidden="true" value={count} max={page.items.length} />
          <strong>{count}</strong>
        </button>)}</div>
      <h3 ref={heading} tabIndex={-1} aria-live="polite">{reportText.selected}{rows.length})</h3>
      {selection && <div className="audit-selection">
        <p>{selection.by === "reference" ? reportText.reference : selection.by === "day" ? reportText.day :
          selection.by === "action" ? reportText.action : reportText.outcome} · {selection.value}</p>
        <Button secondary onClick={() => choose()}>{reportText.reset}</Button>
      </div>}
      <p id="download-scope">{reportText.includes} {rows.length} {reportText.warning} {page.nextCursor && reportText.truncated}</p>
      <div className="actions">
        <Button disabled={busy} aria-describedby="download-scope" onClick={() => void request("json")}>{reportText.json}</Button>
        <Button secondary disabled={busy} aria-describedby="download-scope" onClick={() => void request("csv")}>{reportText.csv}</Button>
      </div>
      <p role="status">{notice}</p>
      <AuditEvents rows={rows.slice(0, visible)} trace={value => choose({ by: "reference", value })} />
      {rows.length > visible && <Button secondary onClick={() => { nextFocus.current = visible; show(visible + batch); }}>{reportText.more}</Button>}
    </>}
  </div>;
}
