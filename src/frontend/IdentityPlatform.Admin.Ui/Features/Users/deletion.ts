import createClient from "openapi-fetch";
import type { paths } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";
import { bounded } from "../Applications/Editor/client";
import { utc } from "../Applications/Editor/input";
import { object } from "../Collection/observation";
import { observeStatus } from "./disablement";
import { addressableUser } from "./profile";
import { userTarget } from "./profileClient";

const user = "/bff/api/v1/users/{id}";
const reviewRoute = "/bff/api/v1/users/{id}/deletion";
const jobRoute = "/bff/api/v1/users/{id}/deletion-job";
const resumeRoute = "/bff/api/v1/users/{id}/deletion-job/resume";
const proofRoute = "/bff/api/v1/users/deletion/antiforgery/token";
type ReviewData = paths[typeof reviewRoute]["get"]["responses"][200]["content"]["application/json"];
type JobData = paths[typeof jobRoute]["get"]["responses"][200]["content"]["application/json"];
type Receipt = paths[typeof user]["delete"]["responses"][202]["content"]["application/json"];
export type DeletionMode = "review" | "job";
export type Review = Pick<ReviewData, "id" | "userName" | "enabled"> & { kind: "review"; expires: number; tag: string };
export type Job = Pick<JobData, "userId" | "jobId" | "state"> & { kind: "job"; expires: number; tag: string };
export type Problem = { kind: "problem"; mode: DeletionMode; message: string; status?: number };
export const unknownDeletion: Problem = { kind: "problem", mode: "job", message: "The request outcome is unknown. Check the deletion job before continuing." };
const client = () => createClient<paths>({ baseUrl: window.location.origin, fetch: bounded });
const options = (signal: AbortSignal) => ({ credentials: "same-origin", cache: "no-store", redirect: "error",
  signal: AbortSignal.any([signal, AbortSignal.timeout(10_000)]) } as const);
const validJobId = (id: unknown): id is string => typeof id === "string" && /^[a-f0-9]{32}$/u.test(id) && id !== "0".repeat(32);
const validTag = (tag: string | null): tag is string => !!tag && /^"[a-f0-9]{64}"$/u.test(tag);

function fail(mode: DeletionMode, status: number, sent = false): Problem {
  if (sent && status === 401) return { kind: "problem", mode: "job", status, message: "Sign in again, then check the deletion job for this user ID." };
  if (sent && ![400, 403, 404, 409, 412, 428].includes(status)) return unknownDeletion;
  const job = mode === "job";
  let message;
  switch (status) {
    case 400: message = "The request was rejected. Reload and review the details."; break;
    case 401: message = "Sign in again to continue."; break;
    case 403: message = "Account deletion requires deletion permission. Deleting or resuming cleanup also requires recent MFA."; break;
    case 404: message = job ? "No deletion job was found for this user ID." : "The account is unavailable. Check whether it has a deletion job."; break;
    case 409: message = job ? "Cleanup cannot be resumed in its current state. Check the deletion job." : "Deletion is unavailable for this account."; break;
    case 412: case 428: message = job ? "The deletion job changed. Check its status before resuming." : "The account changed. Reload and review it before deleting."; break;
    default: message = job ? "Deletion job status is unavailable." : "The deletion review is unavailable.";
  }
  return { kind: "problem", mode, status, message };
}

function elapsed(mode: DeletionMode): Problem {
  return { kind: "problem", mode, message: "The deletion view has expired. Reload to continue." };
}

function checkedExpiry(value: unknown, now: number) {
  const expires = utc(value);
  return expires > now && expires <= now + 300_000 ? expires : 0;
}

/** A job observation survives deletion of the profile and accepts only the original subject and known job. */
function observeJob(id: string, expected: string | null, data: unknown, tag: string | null, now: number): Job | null {
  if (!object(data, ["userId", "jobId", "state", "expiresAt"]) || data.userId !== id || !validJobId(data.jobId) ||
      (expected !== null && expected !== data.jobId) || !validTag(tag) ||
      (data.state !== "pending" && data.state !== "completed" && data.state !== "intervention-required")) return null;
  const expires = checkedExpiry(data.expiresAt, now);
  return expires ? { kind: "job", userId: id, jobId: data.jobId, state: data.state, expires, tag } : null;
}

export async function readDeletion(id: string, mode: DeletionMode, deadline: number, signal: AbortSignal, expected: string | null): Promise<Review | Job | Problem> {
  if (!addressableUser(id)) return fail(mode, 400);
  const request = options(signal);
  const live = () => !request.signal.aborted && Date.now() < deadline;
  try {
    if (!live()) return elapsed(mode);
    const target = { ...request, params: { path: { id } }, pathSerializer: () => userTarget(id) + (mode === "job" ? "/deletion-job" : "/deletion") };
    const result = await client().GET(mode === "job" ? jobRoute : reviewRoute, target);
    if (result.response.status !== 200) return fail(mode, result.response.status);
    if (!live()) return elapsed(mode);
    const tag = result.response.headers.get("etag"), now = Date.now();
    if (mode === "job") return observeJob(id, expected, result.data, tag, now) ?? fail(mode, 503);
    const review = observeStatus(result.data, id, tag, now);
    return review ? { kind: "review", id, userName: review.userName, enabled: review.enabled, tag: review.tag, expires: review.expires } : fail(mode, 503);
  } catch { return fail(mode, 503); }
}

/** Admission and resumption each dispatch once. An unconfirmed write can only lead to a read of the original subject's job. */
export async function changeDeletion(id: string, original: Review | Job, deadline: number, signal: AbortSignal,
  onSend: () => void): Promise<{ kind: "accepted"; jobId: string; expires: number } | Problem> {
  const mode = original.kind;
  if (!addressableUser(id) || !validTag(original.tag) || (original.kind === "review" ? original.id !== id :
      original.userId !== id || original.state !== "intervention-required" || !validJobId(original.jobId))) return fail(mode, 409);
  const api = client(), request = options(signal);
  const limit = Math.min(deadline, original.expires);
  const live = () => !request.signal.aborted && Date.now() < limit;
  let sent = false;
  try {
    if (!live()) return elapsed(mode);
    const proof = await api.GET(proofRoute, request);
    if (proof.response.status !== 200) return fail(mode, proof.response.status);
    if (!object(proof.data, ["requestToken"]) || typeof proof.data.requestToken !== "string" || !/^[A-Za-z0-9_-]{1,4096}$/u.test(proof.data.requestToken)) return fail(mode, 503);
    if (!live()) return elapsed(mode);
    const path = userTarget(id), jobPath = path + "/deletion-job";
    const target = { ...request, pathSerializer: () => mode === "review" ? path : jobPath + "/resume",
      params: { path: { id }, header: { "If-Match": original.tag, "X-CSRF-TOKEN": proof.data.requestToken } } };
    sent = true; onSend();
    const result = mode === "review" ? await api.DELETE(user, target) : await api.POST(resumeRoute, target);
    if (result.response.status !== 202) return fail(mode, result.response.status, sent);
    const receipt: Receipt | undefined = result.data;
    const statusUrl = new URL(jobPath).pathname;
    if (!live() || result.response.headers.has("etag") || result.response.headers.get("location") !== statusUrl ||
        !object(receipt, ["jobId", "statusUrl", "expiresAt"]) || receipt.statusUrl !== statusUrl || !validJobId(receipt.jobId) ||
        (original.kind === "job" && receipt.jobId !== original.jobId)) return unknownDeletion;
    const expires = checkedExpiry(receipt.expiresAt, Date.now());
    return expires ? { kind: "accepted", jobId: receipt.jobId, expires: Math.min(expires, limit) } : unknownDeletion;
  } catch { return fail(mode, 503, sent); }
}
