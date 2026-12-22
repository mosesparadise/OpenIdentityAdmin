import type { Ref } from "react";
import { confirmation, retirement, statusChange } from "./english";

/** Accept only status text and a completion flag. Registration values stay outside the live region. */
export function EditorHeading({ title, heading, registered, statusAction, disclosing }: {
  title: string; heading: Ref<HTMLHeadingElement>; registered?: boolean; statusAction?: "enable" | "disable" | "retire"; disclosing?: boolean;
}) {
  const message = statusAction === "retire" ? retirement.accepted : statusAction === "enable" ? statusChange.enabled : statusAction === "disable" ? statusChange.disabled : registered ? confirmation.registered : undefined;
  return <div role="status" aria-live="polite" aria-atomic="true">
    <h2 id="editor-heading" tabIndex={-1} ref={heading}
      aria-describedby={disclosing ? "secret-warning" : message ? "editor-confirmation" : undefined}>{title}</h2>
    {message && <p id="editor-confirmation" className="editor-help">{message}</p>}
  </div>;
}
