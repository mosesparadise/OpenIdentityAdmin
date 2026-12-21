import type { Ref } from "react";
import { Button } from "../../../Components/Button";
import { pending, stopWaiting } from "./english";

/** Keep the status and the stop action available while the request is in flight. */
export function WorkingView({ operation, heading, stop }: {
  operation: keyof typeof pending; heading: Ref<HTMLHeadingElement>; stop: () => void;
}) {
  const { title, help } = pending[operation];
  return <>
    <div role="status" aria-live="polite" aria-atomic="true">
      <h2 id="editor-heading" tabIndex={-1} ref={heading} aria-describedby="editor-progress editor-stop-help">{title}</h2>
    </div>
    <p id="editor-progress" className="editor-help">{help}</p>
    <p id="editor-stop-help">{operation === "read" ? stopWaiting.read : stopWaiting.change}</p>
    <div className="actions">
      <Button secondary aria-describedby="editor-stop-help" onClick={stop}>{stopWaiting.label}</Button>
    </div>
  </>;
}
