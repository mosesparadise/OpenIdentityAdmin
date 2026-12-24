import { messages, directory } from "./english";
import { DirectorySearch } from "../Collection/DirectorySearch";
import { useCallback, useLayoutEffect, useRef, useState } from "react";
import { Button } from "../../Components/Button";
import { readUsers } from "./client";
import { useCollection } from "../Collection/useCollection";
import type { Query } from "../Collection/observation";
import type { SessionState } from "../Session/observation";
import { observeUsers } from "./observation";
import { ProfileEditor } from "./ProfileEditor";
import { addressableUser } from "./profile";
import { ClaimEditor } from "./ClaimEditor";
import { MembershipEditor } from "./MembershipEditor";
import type { AccountActionKind } from "./disablement";
import { AccountAction } from "./AccountAction";
import { UserTable } from "./UserTable";
import { DeletionEditor } from "./DeletionEditor";
import type { DeletionMode } from "./deletion";

/** Mounts the directory only for the observed live session. History suspension discards rows and search input. */
export function UsersWorkspace({ session, check }: { session: SessionState; check: () => void }) {
  if (session.kind === "authenticated") return <UsersAdministration key={session.subject} expires={session.expires} />;
  const loading = session.kind === "loading";
  const unavailable = session.kind === "unavailable";
  return <section className="applications-card" aria-busy={loading}>
    <div role="status"><h2>{loading ? messages.loading : unavailable ? messages.unavailable : messages.expired}</h2></div>
    {unavailable && <Button secondary onClick={check}>{directory.retry}</Button>}
    {!unavailable && !loading && <Button asChild><a href="/bff/login">{directory.signIn}</a></Button>}
  </section>;
}


type OpenDeletion = (id: string, mode: DeletionMode, origin: string) => void;

function UsersAdministration({ expires }: { expires: number }) {
  const [target, select] = useState<{ id: string; mode: DeletionMode } | null>(null);
  const origin = useRef("");
  if (target) return <DeletionEditor {...target} expires={expires} finish={() => select(null)} />;
  return <UsersPanel expires={expires} initialFocus={origin.current} onDeletion={(id, mode, trigger) => {
    origin.current = trigger; select({ id, mode });
  }} />;
}

function UsersPanel({ expires, initialFocus, onDeletion }: { expires: number; initialFocus: string; onDeletion: OpenDeletion }) {
  const { state, check, query } = useCollection(readUsers, observeUsers);
  const heading = useRef<HTMLHeadingElement>(null);
  const requested = useRef(Boolean(initialFocus));
  const [editor, setEditor] = useState<{ id: string | null } | null>(null);
  const [membership, setMembership] = useState<string | null>(null);
  const [claims, setClaims] = useState<string | null>(null);
  const [action, setAction] = useState<{ id: string; kind: AccountActionKind } | null>(null);
  const [notice, setNotice] = useState("");
  const returnFocus = useRef(initialFocus);
  const refresh = useRef(check);
  refresh.current = check;
  const open = (id: string | null) => {
    returnFocus.current = id === null ? "create-user" : "edit-user-" + encodeURIComponent(id);
    setNotice("");
    setEditor({ id });
  };
  const finish = useCallback((message = "") => {
    if (message) returnFocus.current = "";
    setNotice(message);
    requested.current = true;
    setEditor(null); setMembership(null); setClaims(null); setAction(null);
    refresh.current();
  }, []);
  const reload = (next: Query) => { setNotice(""); requested.current = true; check(next); };
  // Consume the pending search focus before a newly rendered row can set the next return target.
  useLayoutEffect(() => {
    if (requested.current && state.kind !== "loading") {
      requested.current = false;
      (document.getElementById(returnFocus.current) ?? heading.current)?.focus();
      returnFocus.current = "";
    }
  }, [state]);
  const ready = state.kind === "ready";
  const restricted = state.kind === "expired" || state.kind === "forbidden";
  const title = !ready ? messages[state.kind] : state.items.length ? directory.title : directory.empty;

  const review = (id: string, kind: AccountActionKind) => {
    returnFocus.current = ready ? (kind + "-user-") + encodeURIComponent(id) : "membership-user-id";
    setNotice(""); setAction({ id, kind });
  };
  const openClaims = (id: string) => {
    returnFocus.current = ready ? "user-claims-" + encodeURIComponent(id) : "membership-user-id";
    setNotice(""); setClaims(id);
  };
  if (claims) return <ClaimEditor id={claims} expires={expires} finish={finish} />;
  if (action) return <AccountAction {...action} expires={expires} finish={finish} />;
  if (membership) return <MembershipEditor id={membership} expires={expires} finish={finish} />;
  if (editor) return <ProfileEditor id={editor.id} expires={expires} finish={finish} />;
  return <section className="applications-card" aria-labelledby="user-state" aria-busy={state.kind === "loading"}>
    <div role="status" aria-atomic="true">{notice && <p>{notice}</p>}<h2 id="user-state" ref={heading} tabIndex={-1}>{title}</h2>
      {ready && <p>{directory.page} {state.page} · {state.items.length} {state.items.length === 1 ? directory.user : directory.users}</p>}
    </div>
    {ready && !state.items.length && <p>{query.search ? directory.noMatches : directory.noUsers}</p>}
    {ready && <div className="actions"><Button id="create-user" onClick={() => open(null)}>{directory.create}</Button></div>}
    {!restricted && <DirectorySearch id="user" label={directory.prefix} query={query} onSearch={reload} />}
    {ready && state.items.length > 0 && <UserTable onDelete={id => onDeletion(id, "review", "delete-user-" + encodeURIComponent(id))} onClaims={openClaims} items={state.items} page={state.page} onEdit={open} onDisable={id => review(id, "disable")} onUnlock={id => review(id, "unlock")} onRecover={id => review(id, "recover")} onRoles={id => {
      returnFocus.current = "user-roles-" + encodeURIComponent(id); setNotice(""); setMembership(id);
    }} />}
    {ready && <div className="application-pagination"><div className="actions">
      <Button secondary disabled={state.page === 1} onClick={() => reload({ ...query, page: state.page - 1 })}>{directory.previous}</Button>
      <Button secondary disabled={!state.hasNextPage || state.page >= 10000} onClick={() => reload({ ...query, page: state.page + 1 })}>{directory.next}</Button>
    </div></div>}
    {(ready || state.kind === "forbidden" || state.kind === "unavailable") && <KnownUser restricted={state.kind === "forbidden"} onDeletion={onDeletion} onClaims={openClaims} onDisable={id => review(id, "disable")} onUnlock={id => review(id, "unlock")} onRecover={id => review(id, "recover")} onOpen={id => {
      returnFocus.current = "membership-user-id"; setMembership(id);
    }} />}
    {state.kind !== "loading" && <div className="actions">
      {state.kind === "expired" && <Button asChild><a href="/bff/login">{directory.signIn}</a></Button>}
      <Button secondary onClick={() => reload(restricted ? { search: "", page: 1, pageSize: 25 } : query)}>{state.kind === "unavailable" ? directory.retry : directory.reload}</Button>
    </div>}
  </section>;
}

/** Opens a known account without requiring access to the user directory. */
function KnownUser({ restricted, onDeletion, onClaims, onOpen, onDisable, onUnlock, onRecover }: { restricted: boolean; onDeletion: OpenDeletion; onClaims: (id: string) => void; onRecover: (id: string) => void; onUnlock: (id: string) => void; onOpen: (id: string) => void; onDisable: (id: string) => void }) {
  const [id, setId] = useState("");
  const valid = addressableUser(id);
  const invalid = id.length > 0 && !valid;
  return <form className="application-filters" aria-label={directory.known} autoComplete="off" onSubmit={event => {
    event.preventDefault(); if (valid) { if (restricted) onOpen(id); else onDeletion(id, "review", "membership-user-id"); }
  }}>
    <div><label htmlFor="membership-user-id">{directory.id}</label>
      <input id="membership-user-id" value={id} maxLength={450} autoCapitalize="none" spellCheck={false}
        aria-invalid={invalid} aria-describedby={invalid ? "known-help known-error" : "known-help"} onChange={event => setId(event.target.value)} />
      <p id="known-help">{restricted ? directory.manageHint : directory.reviewHint}</p>
      {invalid && <p id="known-error" className="field-error" role="alert">{directory.invalid}</p>}</div>
    {restricted && <><Button type="submit" disabled={!valid}>{directory.roles}</Button>
    <Button secondary type="button" disabled={!valid} onClick={() => onClaims(id)}>{directory.claims}</Button>
    <Button secondary type="button" disabled={!valid} onClick={() => onDisable(id)}>{directory.disable}</Button>
    <Button secondary type="button" disabled={!valid} onClick={() => onUnlock(id)}>{directory.unlock}</Button>
    <Button secondary type="button" disabled={!valid} onClick={() => onRecover(id)}>{directory.recover}</Button></>}
    <Button secondary type={restricted ? "button" : "submit"} disabled={!valid} onClick={restricted ? () => onDeletion(id, "review", "membership-user-id") : undefined}>{directory.review}</Button>
    <Button secondary type="button" disabled={!valid} onClick={() => onDeletion(id, "job", "membership-user-id")}>{directory.check}</Button>
  </form>;
}
