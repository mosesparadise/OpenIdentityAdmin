import { labels, deletionText } from "./english";
import { useLayoutEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { Button } from "../../Components/Button";
import { bindLifecycle } from "../Applications/Editor/lifecycle";
import { changeDeletion, readDeletion, unknownDeletion, type DeletionMode, type Job, type Problem, type Review } from "./deletion";

type View = Review | Job | Problem | { kind: "loading" | "writing"; mode: DeletionMode };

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
        message: deletionText.cleared });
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
    <h2 ref={heading} tabIndex={-1} id="deletion-title">{inJob ? deletionText.job : deletionText.account}</h2>
    {view.kind === "review" && <AccountReview view={view} />}
    {view.kind === "job" && <JobStatus job={view} />}
    {view.kind === "problem" && <p role="alert">{view.message}</p>}
    {loading && <p role="status">{view.kind === "writing" ? deletionText.sending : inJob ? deletionText.loadingJob : deletionText.loadingReview}</p>}
    {canConfirm && (confirming ? <div className="editor-notice" role="group" aria-labelledby="deletion-confirm" aria-describedby="deletion-target deletion-effect">
      <p id="deletion-confirm">{inJob ? deletionText.resumeQuestion : deletionText.deleteQuestion}</p>
      <div className="actions">
        <Button ref={cancel} secondary onClick={() => { restore.current = true; confirm(false); }}>{inJob ? deletionText.cancelResume : deletionText.cancelDelete}</Button>
        <Button aria-describedby="deletion-confirm deletion-target deletion-effect" onClick={() => void submit()}>{inJob ? deletionText.resume : deletionText.delete}</Button>
      </div>
    </div> : <div className="actions"><Button ref={trigger} onClick={() => confirm(true)}>{inJob ? deletionText.review : deletionText.continue}</Button></div>)}
    <div className="actions">
      {view.kind === "job" && !confirming && <Button secondary onClick={() => reload("job")}>{deletionText.refresh}</Button>}
      {view.kind === "problem" && (view.status === 401 ? <Button asChild><a href="/bff/login">{deletionText.signIn}</a></Button> : <>
        {(!inJob || (view.status === 404 && !expected.current)) && <Button onClick={() => reload("review")}>{deletionText.reload}</Button>}
        {(inJob || view.status === 404 || view.status === 409) && <Button secondary onClick={() => reload("job")}>{deletionText.check}</Button>}
      </>)}
      <Button secondary disabled={view.kind === "writing"} onClick={finish}>{deletionText.back}</Button>
    </div>
  </section>;
}

function AccountReview({ view }: { view: Review }) {
  return <>
    <dl id="deletion-target" className="application-detail-grid">
      <div><dt>{deletionText.name}</dt><dd>{view.userName}</dd></div>
      <div><dt>{deletionText.id}</dt><dd className="application-client-id">{view.id}</dd></div>
      <div><dt>{deletionText.status}</dt><dd>{view.enabled ? deletionText.enabled : deletionText.disabled}</dd></div>
    </dl>
    <div className="editor-notice" id="deletion-effect"><p>{deletionText.impact}</p>
    <p>{deletionText.retention}</p></div>
  </>;
}

function JobStatus({ job }: { job: Job }) {
  return <>
    <p role="status">{labels[job.state]}</p>
    <dl id="deletion-target" className="application-detail-grid">
      <div><dt>{deletionText.id}</dt><dd className="application-client-id">{job.userId}</dd></div>
      <div><dt>{deletionText.jobId}</dt><dd className="application-client-id">{job.jobId}</dd></div>
    </dl>
    {job.state === "completed" ? <p>{deletionText.completed}</p> :
      <p id="deletion-effect">{deletionText.blocked} {job.state === "intervention-required" ? deletionText.eligible : deletionText.pending}</p>}
  </>;
}
