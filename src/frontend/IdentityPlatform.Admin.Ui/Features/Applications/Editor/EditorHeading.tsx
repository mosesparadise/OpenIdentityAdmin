import type { Ref } from "react";
import { confirmation } from "./english";

/** Accept only status text and a completion flag. Registration values stay outside the live region. */
export function EditorHeading({ title, heading, registered, disclosing }: {
  title: string; heading: Ref<HTMLHeadingElement>; registered?: boolean; disclosing?: boolean;
}) {
  return <div role="status" aria-live="polite" aria-atomic="true">
    <h2 id="editor-heading" tabIndex={-1} ref={heading}
      aria-describedby={disclosing ? "secret-warning" : registered ? "editor-confirmation" : undefined}>{title}</h2>
    {registered && <p id="editor-confirmation" className="editor-help">{confirmation.registered}</p>}
  </div>;
}
