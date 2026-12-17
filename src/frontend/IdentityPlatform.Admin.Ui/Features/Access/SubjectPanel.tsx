import { useEffect, useRef, useState } from "react";
import { Button } from "../../Components/Button";
import { subjectReview, type Reason, type Review } from "./client";

const progress = { queued: "Queued", processing: "In progress", stopped: "Stopped", succeeded: "Completed" };
const causes = { none: "", authority: "The previous operator no longer has permission.", clock: "Check the service clock.",
  target: "Check the original grant records.", storage: "Check database availability and the original grant records." };

export function SubjectPanel({ user, expires, close }: { user: string; expires: number; close: () => void }) {
  const [submitted, setSubmitted] = useState(false);
  const [review, setReview] = useState<Review>();
  const [message, tell] = useState("");
  const [busy, wait] = useState(false);
  const heading = useRef<HTMLHeadingElement>(null);
  const pending = useRef<AbortController | null>(null);
  const job = review?.job, resume = job?.state === "stopped";
  const deadline = Math.min(expires, review ? Date.parse(review.expiresAt) : expires);
  const canSubmit = review && !submitted && (resume || !job || job.state === "succeeded");

  async function load(reason?: Reason) {
    if (pending.current || Date.now() >= deadline || (reason && !canSubmit)) return;
    const controller = new AbortController();
    pending.current = controller; wait(true); tell("");
    const result = await subjectReview(user, controller.signal, deadline, reason && review ? {
      subject: user, version: resume ? job.version : review.version, reason, confirmed: true, resumeJobId: resume ? job.id : null
    } : undefined);
    if (controller.signal.aborted) return;
    pending.current = null; wait(false);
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
      pending.current?.abort(); pending.current = null; wait(false); setReview(undefined);
      tell("Review expired. Refresh to check the latest job.");
    }, Math.max(0, deadline - Date.now()));
    return () => window.clearTimeout(timer);
  }, [deadline]);

  return <section className="applications-card" aria-busy={busy}>
    <h2 ref={heading} tabIndex={-1}>Review all managed grants</h2>
    {review && <p className="access-detail" id="review-user">User ID · {user}</p>}
    <div role="status" aria-atomic="true">
      {busy ? <p>Checking grants…</p> : message && <p>{message}</p>}
      {job && <><p className="access-detail">Latest job · {job.id}</p>
        <p>{progress[job.state]} · {job.processed} of {job.total} grants processed</p>
        {resume && <p>{causes[job.failure]} Unprocessed grants remain blocked. Resolve the issue before resuming.</p>}</>}
    </div>
    {canSubmit && review && <form key={review.version + job?.version} onSubmit={event => {
      event.preventDefault(); void load(new FormData(event.currentTarget).get("reason") as Reason);
    }}>
      <p id="review-impact">{resume ? "Resume only the remaining grants from this job." :
        "This affects all " + review.grantCount + " current managed grants across applications, regardless of filters. It also suspends existing preapproval for this user."}</p>
      <p>Linked tokens lose access. Issuer and application sessions may remain open. Later approvals are separate.</p>
      <div className="application-filters">
        <div><label htmlFor="subject-reason">Reason</label><select id="subject-reason" name="reason" required defaultValue="">
          <option value="" disabled>Select a reason</option><option value="account-request">Account holder request</option>
          <option value="security-review">Security review</option></select></div>
        <Button type="submit" aria-describedby="review-user review-impact" disabled={busy}>{resume ? "Confirm resume" :
          review.grantCount === 0 ? "Confirm suspend preapproval" : "Confirm revoke all grants"}</Button>
      </div>
    </form>}
    <div className="actions">
      <Button secondary disabled={busy} onClick={() => void load()}>Refresh review</Button>
      <Button secondary disabled={busy} onClick={close}>Back to authorizations</Button>
    </div>
  </section>;
}
