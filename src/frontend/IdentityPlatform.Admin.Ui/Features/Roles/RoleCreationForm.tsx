import { creation } from "./english";
import { useLayoutEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { Button } from "../../Components/Button";
import { bindLifecycle } from "../Applications/Editor/lifecycle";
import { validText } from "../Collection/observation";
import { createRole, unknownOutcome } from "./createRole";

export function RoleCreationForm({ expires, finish }: { expires: number; finish: (message?: string) => void }) {
  const [name, setName] = useState("");
  const [invalid, setInvalid] = useState(false);
  const [problem, setProblem] = useState("");
  const [busy, setBusy] = useState(false);
  const request = useRef<AbortController | null>(null);
  const sent = useRef(false);
  const heading = useRef<HTMLHeadingElement>(null);
  const field = useRef<HTMLInputElement>(null);
  useLayoutEffect(() => {
    const clear = () => {
      request.current?.abort();
      setName(""); setBusy(false);
      setProblem(sent.current ? unknownOutcome : creation.cleared);
    };
    const checkDeadline = () => { if (Date.now() >= expires) clear(); };
    const unbind = bindLifecycle({ suspend: clear, checkDeadline }, window, document, flushSync);
    const timer = setTimeout(checkDeadline, Math.max(0, expires - Date.now()));
    checkDeadline();
    return () => { clearTimeout(timer); unbind(); request.current?.abort(); };
  }, [expires]);
  useLayoutEffect(() => { heading.current?.focus(); }, [problem]);
  async function submit() {
    if (request.current || problem) return;
    if (!validText(name, 256)) { setInvalid(true); field.current?.focus(); return; }
    const owner = request.current = new AbortController();
    setBusy(true);
    const error = await createRole(name, expires, owner.signal, () => { sent.current = true; });
    if (owner.signal.aborted) return;
    if (!error) { finish(creation.created); return; }
    setName(""); setBusy(false); setProblem(error);
  }
  return <section className="applications-card application-editor" aria-labelledby="role-create-heading" aria-busy={busy}>
    <h2 id="role-create-heading" tabIndex={-1} ref={heading}>{problem ? creation.title : creation.create}</h2>
    {problem ? <><p role="alert">{problem}</p><Button secondary onClick={() => finish()}>{creation.back}</Button></> :
      <form className="application-editor-form" noValidate autoComplete="off" onSubmit={event => { event.preventDefault(); void submit(); }}>
        <p>{creation.description}</p>
        <div><label htmlFor="new-role-name">{creation.name}</label>
          <input id="new-role-name" ref={field} required maxLength={256} value={name} disabled={busy}
            aria-invalid={invalid} aria-describedby={invalid ? "role-name-help role-name-error" : "role-name-help"}
            onChange={event => { setName(event.target.value); if (invalid) setInvalid(!validText(event.target.value, 256)); }} />
          <p id="role-name-help">{creation.hint}</p>
          {invalid && <p className="field-error" id="role-name-error" role="alert">{creation.invalid}</p>}
        </div>
        <div className="actions"><Button type="submit" disabled={busy}>{busy ? creation.busy : creation.create}</Button>
          <Button secondary type="button" disabled={busy} onClick={() => finish()}>{creation.cancel}</Button></div>
      </form>}
  </section>;
}
