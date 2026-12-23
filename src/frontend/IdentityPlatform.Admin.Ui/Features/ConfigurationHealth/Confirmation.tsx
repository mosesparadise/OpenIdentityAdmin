import { confirmation } from "./english";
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
    <Button secondary onClick={() => modal.current?.showModal()} aria-label={confirmation.forApplication + item.applicationId}>{confirmation.check}</Button>
    <dialog ref={modal} aria-labelledby={label} aria-describedby={label + "-description"} aria-busy={busy}
      onCancel={event => { if (request.current) event.preventDefault(); }}>
      <h2 id={label}>{confirmation.heading}</h2>
      <div id={label + "-description"}>
        <p>{item.applicationId}</p>
        <p>{confirmation.description}</p>
      </div>
      <div className="actions">
        <Button secondary disabled={busy} onClick={() => modal.current?.close()}>{confirmation.cancel}</Button>
        <Button aria-describedby={label + "-description"} disabled={busy} onClick={() => void submit()}>{confirmation.confirm}</Button>
      </div>
      {busy && <p role="status">{confirmation.busy}</p>}
    </dialog>
  </>;
}
