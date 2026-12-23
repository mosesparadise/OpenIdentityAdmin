import { subjectText, progress, causes } from "./english";
import { useEffect, useRef, useState } from "react";
import { Button } from "../../Components/Button";
import { subjectReview, type Reason, type Review } from "./client";

export function SubjectPanel({ user, expires, close }: { user: string; expires: number; close: () => void }) {
  const [submitted, setSubmitted] = useState(false);
  const [review, setReview] = useState<Review>();
  const [message, tell] = useState("");
  const [operation, setOperation] = useState<"checking" | "sending" | null>(null);
  const busy = operation !== null;
  const heading = useRef<HTMLHeadingElement>(null);
  const pending = useRef<AbortController | null>(null);
  const job = review?.job, resume = job?.state === "stopped";
  const deadline = Math.min(expires, review ? Date.parse(review.expiresAt) : expires);
  const canSubmit = review && !submitted && (resume || !job || job.state === "succeeded");

  async function load(reason?: Reason) {
    if (pending.current || Date.now() >= deadline || (reason && !canSubmit)) return;
    const controller = new AbortController();
    pending.current = controller; setOperation(reason ? "sending" : "checking"); tell("");
    const result = await subjectReview(user, controller.signal, deadline, reason && review ? {
      subject: user, version: resume ? job.version : review.version, reason, confirmed: true, resumeJobId: resume ? job.id : null
    } : undefined);
    if (controller.signal.aborted) return;
    pending.current = null; setOperation(null);
    setSubmitted(!!reason);
    setReview(typeof result === "string" ? undefined : result);
    if (typeof result === "string") tell(result);
    heading.current?.focus();
  }
  useEffect(() => {
    void load();
    return () => { pending.current?.abort(); pending.current = null; };
  }, []);
  useEffect(() => {
    const timer = window.setTimeout(() => {
      pending.current?.abort(); pending.current = null; setOperation(null); setReview(undefined);
      tell(operation === "sending" ? subjectText.unknown : subjectText.expired);
    }, Math.max(0, deadline - Date.now()));
    return () => window.clearTimeout(timer);
  }, [deadline, operation]);

  return <section className="applications-card" aria-busy={busy}>
    <h2 ref={heading} tabIndex={-1}>{subjectText.title}</h2>
    {review && <p className="access-detail" id="review-user">{subjectText.user} {user}</p>}
    <div role="status" aria-atomic="true">
      {operation ? <p>{subjectText[operation]}</p> : message && <p>{message}</p>}
      {!busy && submitted && job && <p>{subjectText.accepted}</p>}
      {job && <><p className="access-detail" id="subject-job">{subjectText.job} <span id="subject-job-id">{job.id}</span></p>
        <p>{progress[job.state]} · {job.processed} {subjectText.of} {job.total} {subjectText.processed}</p>
        {resume && <p>{causes[job.failure]} {subjectText.blocked}</p>}</>}
    </div>
    {canSubmit && review && <form key={review.version + job?.version} onSubmit={event => {
      event.preventDefault(); void load(new FormData(event.currentTarget).get("reason") as Reason);
    }}>
      <p id="review-impact">{resume ? subjectText.remaining + (job.total - job.processed) :
        subjectText.affects + review.grantCount + subjectText.across}</p>
      <p id="review-effect">{subjectText.effect}</p>
      <div className="application-filters">
        <div><label htmlFor="subject-reason">{subjectText.reason}</label><select id="subject-reason" name="reason" disabled={busy} required defaultValue="">
          <option value="" disabled>{subjectText.choose}</option><option value="account-request">{subjectText.request}</option>
          <option value="security-review">{subjectText.security}</option></select></div>
        <Button type="submit" aria-describedby={resume ? "review-user subject-job review-impact review-effect" : "review-user review-impact review-effect"} disabled={busy}>{resume ? subjectText.resume :
          review.grantCount === 0 ? subjectText.suspend : subjectText.confirm}</Button>
      </div>
    </form>}
    <div className="actions">
      <Button secondary disabled={busy} onClick={() => void load()}>{subjectText.refresh}</Button>
      <Button secondary disabled={busy} onClick={close}>{subjectText.back}</Button>
    </div>
  </section>;
}
