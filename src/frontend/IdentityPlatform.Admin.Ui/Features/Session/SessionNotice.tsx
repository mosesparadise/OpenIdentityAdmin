import { Button } from "../../Components/Button";
import { actions, messages } from "./english";
import type { SessionState } from "./observation";

type Notice = {
  session: Exclude<SessionState, { kind: "authenticated" }>;
  check: () => void;
  labels: { signIn: string; retry?: string; checking?: string };
  titles?: { loading: string; expired: string; unavailable: string };
  prompt?: string;
  guidance?: string;
};

/** Keep one polite announcement target across checking, failed reads, expiry and sign-in. */
export function SessionNotice({ session, check, labels, titles, prompt, guidance }: Notice) {
  const loading = session.kind === "loading";
  const failed = session.kind === "unavailable";
  const message = messages[session.kind];
  const title = loading ? titles?.loading ?? labels.checking : failed ? titles?.unavailable : prompt ?? titles?.expired;
  return <section className="applications-card" aria-busy={loading} aria-labelledby="session-state">
    <div role="status" aria-live="polite" aria-atomic="true">
      <h2 id="session-state">{title ?? message.title}</h2>
      <p>{session.kind === "anonymous" && guidance ? guidance : message.description}</p>
    </div>
    {!loading && <div className="actions">
      {failed ? <Button onClick={check}>{labels.retry ?? actions.retry}</Button> :
        <Button asChild><a href="/bff/login">{labels.signIn}</a></Button>}
    </div>}
  </section>;
}
