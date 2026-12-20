import { useEffect, useRef, useState } from "react";
import { Button } from "../../Components/Button";
import type { Item } from "./client";
import { evaluate, uncertain } from "./evaluation";

export function Confirmation({ item, deadline, finish }: {
  item: Item; deadline: number; finish: (message: string | null) => void;
}) {
  const modal = useRef<HTMLDialogElement>(null);
  const request = useRef<AbortController | null>(null);
  const [busy, setBusy] = useState(false);
  const label = "check-" + item.applicationId;
  useEffect(() => () => request.current?.abort(), []);
  async function submit() {
    if (request.current) return;
    const operation = new AbortController();
    request.current = operation;
    setBusy(true);
    const message = await evaluate(item, deadline, operation.signal).catch(() => uncertain);
    if (operation.signal.aborted) return;
    modal.current?.close();
    finish(message);
  }
  return <>
    <Button secondary onClick={() => modal.current?.showModal()} aria-label={"Check now for " + item.applicationId}>Check now</Button>
    <dialog ref={modal} aria-labelledby={label} aria-describedby={label + "-description"} aria-busy={busy}
      onCancel={event => { if (request.current) event.preventDefault(); }}>
      <h2 id={label}>Check this application?</h2>
      <div id={label + "-description"}>
        <p>{item.applicationId}</p>
        <p>Run all five rules and update finding history. This records an audit event and leaves application settings unchanged.</p>
      </div>
      <div className="actions">
        <Button secondary disabled={busy} onClick={() => modal.current?.close()}>Cancel</Button>
        <Button disabled={busy} onClick={() => void submit()}>Confirm check</Button>
      </div>
      {busy && <p role="status">Checking configuration…</p>}
    </dialog>
  </>;
}
