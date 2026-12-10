import { useLayoutEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { Button } from "../../Components/Button";
import { bindLifecycle } from "../Applications/Editor/lifecycle";
import { changeDeletion, readDeletion, unknownDeletion, type DeletionMode, type Job, type Problem, type Review } from "./deletion";

type View = Review | Job | Problem | { kind: "loading" | "writing"; mode: DeletionMode };
const labels = { pending: "Pending", completed: "Completed", "intervention-required": "Intervention required" };

export function DeletionEditor({ id, mode, expires, finish }: { id: string; mode: DeletionMode; expires: number; finish(): void }) {
  const [read, requestRead] = useState({ mode, until: expires });
  const [view, show] = useState<View>({ kind: "loading", mode });
  const [confirming, confirm] = useState(false);
  const owner = useRef<AbortController | null>(null);
  const deadline = useRef(expires);
  const timer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);
  const sent = useRef(false);
  const writing = useRef(false);
  const expected = useRef<string | null>(null);
  const heading = useRef<HTMLHeadingElement>(null);
  const cancel = useRef<HTMLButtonElement>(null);
  const trigger = useRef<HTMLButtonElement>(null);
  const restore = useRef(false);

  function clear(problem: Problem) {
    owner.current?.abort(); clearTimeout(timer.current);
    confirm(false); show(problem); writing.current = false;
  }
  useLayoutEffect(() => {
    const controller = owner.current = new AbortController();
    deadline.current = read.until; sent.current = false; writing.current = false; restore.current = false;
    confirm(false); show({ kind: "loading", mode: read.mode });
    const suspend = () => {
      if (!controller.signal.aborted) clear(sent.current ? unknownDeletion : { kind: "problem", mode: read.mode,
        message: "This view was cleared. Reload to continue." });
    };
    const checkDeadline = () => { if (Date.now() >= deadline.current) suspend(); };
    const arm = () => {
      clearTimeout(timer.current);
      timer.current = setTimeout(checkDeadline, Math.max(0, deadline.current - Date.now()));
    };
    const unbind = bindLifecycle({ suspend, checkDeadline }, window, document, flushSync);
    if (document.visibilityState === "hidden") suspend();
    else {
      arm();
      void readDeletion(id, read.mode, deadline.current, controller.signal, expected.current).then(result => {
        if (controller.signal.aborted) return;
        if (result.kind === "problem") { clear(result); return; }
        if (result.kind === "job") expected.current = result.jobId;
        deadline.current = Math.min(read.until, result.expires); arm(); show(result);
      });
    }
    return () => { unbind(); controller.abort(); clearTimeout(timer.current); };
  }, [id, read]);
  useLayoutEffect(() => {
    if (confirming) cancel.current?.focus();
    else if (restore.current) { restore.current = false; trigger.current?.focus(); }
    else heading.current?.focus();
  }, [view, confirming]);

  async function submit() {
    const controller = owner.current;
    if (!confirming || writing.current || !controller || controller.signal.aborted ||
        (view.kind !== "review" && !(view.kind === "job" && view.state === "intervention-required"))) return;
    writing.current = true; confirm(false); show({ kind: "writing", mode: view.kind });
    const result = await changeDeletion(id, view, deadline.current, controller.signal, () => { sent.current = true; });
    if (controller.signal.aborted) return;
    if (result.kind === "problem") { clear(result); return; }
    expected.current = result.jobId;
    requestRead({ mode: "job", until: Math.min(expires, result.expires) });
  }
  const reload = (next: DeletionMode) => requestRead({ mode: next, until: expires });
  const inJob = (view.kind === "review" || view.kind === "job" ? view.kind : view.mode) === "job";
  const loading = view.kind === "loading" || view.kind === "writing";
  const canConfirm = view.kind === "review" || (view.kind === "job" && view.state === "intervention-required");
  return <section className="applications-card application-editor" aria-labelledby="deletion-title" aria-busy={loading}>
    <h2 ref={heading} tabIndex={-1} id="deletion-title">{inJob ? "Deletion job" : "Delete account"}</h2>
    {view.kind === "review" && <AccountReview view={view} />}
    {view.kind === "job" && <JobStatus job={view} />}
    {view.kind === "problem" && <p role="alert">{view.message}</p>}
    {loading && <p role="status">{view.kind === "writing" ? "Submitting request…" : inJob ? "Loading deletion job…" : "Loading deletion review…"}</p>}
    {canConfirm && (confirming ? <div className="editor-notice" role="group" aria-labelledby="deletion-confirm">
      <p id="deletion-confirm">{inJob ? "Resume cleanup of this deletion job under your current authority?" : "Permanently delete this account? You cannot undo this action."}</p>
      <div className="actions">
        <Button ref={cancel} secondary onClick={() => { restore.current = true; confirm(false); }}>{inJob ? "Cancel resumption" : "Cancel deletion"}</Button>
        <Button onClick={() => void submit()}>{inJob ? "Resume cleanup" : "Permanently delete account"}</Button>
      </div>
    </div> : <div className="actions"><Button ref={trigger} onClick={() => confirm(true)}>{inJob ? "Review resumption" : "Continue to confirmation"}</Button></div>)}
    <div className="actions">
      {view.kind === "job" && !confirming && <Button secondary onClick={() => reload("job")}>Refresh job status</Button>}
      {view.kind === "problem" && (view.status === 401 ? <Button asChild><a href="/bff/login">Sign in</a></Button> : <>
        {(!inJob || (view.status === 404 && !expected.current)) && <Button onClick={() => reload("review")}>Reload deletion review</Button>}
        {(inJob || view.status === 404 || view.status === 409) && <Button secondary onClick={() => reload("job")}>Check deletion job</Button>}
      </>)}
      <Button secondary disabled={view.kind === "writing"} onClick={finish}>Back to users</Button>
    </div>
  </section>;
}

function AccountReview({ view }: { view: Review }) {
  return <>
    <dl className="application-detail-grid">
      <div><dt>Username</dt><dd>{view.userName}</dd></div>
      <div><dt>User ID</dt><dd className="application-client-id">{view.id}</dd></div>
      <div><dt>Sign-in</dt><dd>{view.enabled ? "Enabled" : "Disabled"}</dd></div>
    </dl>
    <div className="editor-notice"><p>Once accepted, deletion blocks sign-in, new token issuance, renewal and account recovery. Platform-owned APIs deny access within five seconds. Cleanup revokes local sessions and grants.
      An API that validates tokens offline may accept an existing token until it expires, plus its allowed clock skew. External applications control their own sessions.</p>
    <p>Cleanup removes the live profile, contact details, sign-in credentials, claims and memberships. The username remains reserved until cleanup completes.
      The original user ID stays reserved permanently. The job stays available throughout cleanup and for the configured retention period after completion. Sanitized audit events follow the audit retention policy.</p></div>
  </>;
}

function JobStatus({ job }: { job: Job }) {
  return <>
    <p role="status">{labels[job.state]}</p>
    <dl className="application-detail-grid">
      <div><dt>User ID</dt><dd className="application-client-id">{job.userId}</dd></div>
      <div><dt>Job ID</dt><dd className="application-client-id">{job.jobId}</dd></div>
    </dl>
    {job.state === "completed" ? <p>Cleanup is complete. The old account has released its username. A new account gets a new user ID.</p> :
      <p>The account remains blocked and the username stays reserved. {job.state === "intervention-required" ? "An authorized administrator with recent MFA can resume this job." : "Cleanup is pending."}</p>}
  </>;
}
