import { profileFeedback } from "./english";
import { object } from "../Collection/observation";
import { observeProfile, type Profile, type ProfileInput } from "./profile";
import type { ProfileClient } from "./profileClient";

type Problem = "expired" | "forbidden" | "missing" | "invalid" | "protected" | "conflict" | "stale" | "unavailable" | "cleared" | "unknown";
export type ProfileState =
  | { kind: "loading" } | { kind: "saving" }
  | { kind: "form"; base: Profile | null }
  | { kind: "problem"; reason: Problem };

function problem(status: number): Problem {
  switch (status) {
    case 401: return "expired";
    case 403: return "forbidden";
    case 404: return "missing";
    case 400: return "invalid";
    case 409: return "conflict";
    case 412: case 428: return "stale";
    default: return "unavailable";
  }
}

/** Isolates one editor. Late reads and proof responses cannot restore a cleared form or send a write. */
export class ProfileController {
  private state: ProfileState = { kind: "loading" };
  private request?: AbortController;
  private timer?: ReturnType<typeof setTimeout>;
  private deadline: number;
  private sent = false;
  private disposed = false;

  constructor(private readonly id: string | null, private readonly sessionExpires: number, private readonly api: ProfileClient,
    private readonly publish: (state: ProfileState) => void, private readonly saved: (message: string) => void,
    private readonly now = Date.now) { this.deadline = sessionExpires; }

  async open(): Promise<void> {
    if (this.disposed || this.state.kind === "saving") return;
    this.clear();
    this.deadline = this.sessionExpires;
    this.emit({ kind: "loading" });
    if (!this.checkDeadline()) return;
    this.arm();
    if (this.id === null) { this.emit({ kind: "form", base: null }); return; }
    const request = this.request = new AbortController();
    try {
      const result = await this.api.read(this.id, request.signal);
      if (!this.current(request)) return;
      if (result.status !== 200) { this.fail(result.status === 409 ? "protected" : problem(result.status)); return; }
      const base = observeProfile(result, this.id, this.now());
      if (!base) { this.fail("unavailable"); return; }
      this.deadline = Math.min(this.sessionExpires, base.expires);
      this.arm();
      this.emit({ kind: "form", base });
    } catch { if (this.current(request)) this.fail("unavailable"); }
  }

  async save(input: ProfileInput): Promise<void> {
    if (this.disposed || this.state.kind !== "form" || !this.checkDeadline()) return;
    const base = this.state.base;
    const request = this.request = new AbortController();
    this.emit({ kind: "saving" });
    try {
      const proof = await this.api.proof(request.signal);
      if (!this.current(request)) return;
      if (proof.status !== 200) { this.fail(problem(proof.status)); return; }
      if (!object(proof.value, ["requestToken"]) || typeof proof.value.requestToken !== "string" ||
          !/^[A-Za-z0-9_-]{1,4096}$/u.test(proof.value.requestToken)) { this.fail("unavailable"); return; }
      this.sent = true;
      const result = base
        ? await this.api.update(base.id, base.etag, input, proof.value.requestToken, request.signal)
        : await this.api.create(input, proof.value.requestToken, request.signal);
      if (!this.current(request)) return;
      if (result.status !== (base ? 200 : 201)) {
        const reason = problem(result.status);
        this.fail(reason === "unavailable" ? "unknown" : reason);
        return;
      }
      const next = observeProfile(result, this.id, this.now());
      if (!next || (base && base.etag === next.etag) || next.userName !== input.userName || next.email !== input.email || next.enabled !== (base?.enabled ?? true)) {
        this.fail("unknown"); return;
      }
      this.dispose();
      this.saved(base ? profileFeedback.updated : profileFeedback.created);
    } catch { if (this.current(request)) this.fail(this.sent ? "unknown" : "unavailable"); }
  }

  checkDeadline(): boolean {
    if (this.disposed || this.state.kind === "problem") return false;
    if (this.now() < this.deadline) return true;
    this.fail(this.sent ? "unknown" : "expired");
    return false;
  }
  suspend(): void {
    if (!this.disposed && this.state.kind !== "problem") this.fail(this.sent ? "unknown" : "cleared");
  }
  dispose(): void { this.disposed = true; this.clear(); }
  private arm(): void {
    clearTimeout(this.timer);
    this.timer = setTimeout(() => { if (this.checkDeadline()) this.arm(); }, Math.max(0, this.deadline - this.now()));
  }
  private current(request: AbortController): boolean {
    return !this.disposed && !request.signal.aborted && this.checkDeadline();
  }
  private clear(): void {
    this.request?.abort();
    clearTimeout(this.timer);
    this.sent = false;
  }
  private fail(reason: Problem): void {
    this.clear();
    this.emit({ kind: "problem", reason });
  }
  private emit(state: ProfileState): void { this.state = state; this.publish(state); }
}
