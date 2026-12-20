import { useRef } from "react";
import { messages, actions } from "./english";
import { Button } from "../../Components/Button";
import { Icon } from "../../Components/Icon";
import type { SessionState } from "./observation";

/** Describes only a currently observed local session, never current management permission or remote logout success. */
export function SessionPanel({ state, check, detail = false }: { state: SessionState; check: () => void; detail?: boolean }) {
  const heading = useRef<HTMLHeadingElement>(null);
  function recheck() {
    // Move focus before the invoking button can be disabled or removed.
    heading.current?.focus();
    check();
  }
  const live = state.kind === "authenticated";
  const loading = state.kind === "loading";
  const { title, description } = messages[state.kind];
  return <section className="session-card" aria-labelledby="session-state" aria-busy={loading}>
    <div className="session-icon"><Icon name={live ? "check" : "shield"} /></div>
    <div className="session-content"><div role="status" aria-live="polite" aria-atomic="true"><h2 ref={heading} tabIndex={-1} id="session-state">{title}</h2><p>{description}</p></div>
      {live && detail && <dl className="session-details"><div><dt>{actions.account}</dt><dd className="account-id">{state.subject}</dd></div>
        <div><dt>{actions.until}</dt><dd><time dateTime={new Date(state.expires).toISOString()}>{new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "long" }).format(state.expires)}</time></dd></div></dl>}
      <div className="actions">
        {live && !detail && <Button asChild><a href="/session">{actions.view} <Icon name="arrow" /></a></Button>}
        {live && <Button asChild secondary><a href="/bff/logout"><Icon name="exit" />{actions.signOut}</a></Button>}
        {!live && !loading && <Button asChild><a href="/bff/login">{actions.signIn} <Icon name="arrow" /></a></Button>}
        {(detail || state.kind === "unavailable" || state.kind === "elapsed") && <Button secondary disabled={loading} onClick={recheck}>{state.kind === "unavailable" ? actions.retry : actions.check}</Button>}
      </div>
    </div>
  </section>;
}
