import { useCallback, useEffect, useRef, useState } from "react";
import { Button } from "../../Components/Button";
import { readUsers } from "./client";
import { useCollection } from "../Collection/useCollection";
import type { Query } from "../Collection/observation";
import type { SessionState } from "../Session/observation";
import { observeUsers } from "./observation";
import { ProfileEditor } from "./ProfileEditor";
import { UserTable } from "./UserTable";

/** Mounts the directory only for the observed live session. History suspension discards rows and search input. */
export function UsersWorkspace({ session, check }: { session: SessionState; check: () => void }) {
  if (session.kind === "authenticated") return <UsersPanel key={session.subject} expires={session.expires} />;
  const loading = session.kind === "loading";
  const unavailable = session.kind === "unavailable";
  return <section className="applications-card" aria-busy={loading}>
    <div role="status"><h2>{loading ? messages.loading : unavailable ? messages.unavailable : messages.expired}</h2></div>
    {unavailable && <Button secondary onClick={check}>Try again</Button>}
    {!unavailable && !loading && <Button asChild><a href="/bff/login">Sign in</a></Button>}
  </section>;
}

const messages = {
  loading: "Loading users…", expired: "Sign in to view users",
  forbidden: "User access is restricted", unavailable: "Users are unavailable"
};

function UsersPanel({ expires }: { expires: number }) {
  const { state, check, query } = useCollection(readUsers, observeUsers);
  const heading = useRef<HTMLHeadingElement>(null);
  const requested = useRef(false);
  const [editor, setEditor] = useState<{ id: string | null } | null>(null);
  const [notice, setNotice] = useState("");
  const returnFocus = useRef("");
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
    setEditor(null);
    refresh.current();
  }, []);
  const reload = (next: Query) => { setNotice(""); requested.current = true; check(next); };
  useEffect(() => {
    if (requested.current && state.kind !== "loading") {
      requested.current = false;
      (document.getElementById(returnFocus.current) ?? heading.current)?.focus();
      returnFocus.current = "";
    }
  }, [state]);
  const ready = state.kind === "ready";
  const restricted = state.kind === "expired" || state.kind === "forbidden";
  const title = !ready ? messages[state.kind] : state.items.length ? "User directory" : "No matching users";

  if (editor) return <ProfileEditor id={editor.id} expires={expires} finish={finish} />;
  return <section className="applications-card" aria-labelledby="user-state" aria-busy={state.kind === "loading"}>
    <div role="status" aria-atomic="true">{notice && <p>{notice}</p>}<h2 id="user-state" ref={heading} tabIndex={-1}>{title}</h2>
      {ready && <p>Page {state.page} · {state.items.length} {state.items.length === 1 ? "user" : "users"}</p>}
    </div>
    {ready && <div className="actions"><Button id="create-user" onClick={() => open(null)}>Create user</Button></div>}
    {!restricted && <form className="application-filters" autoComplete="off" onSubmit={event => {
      event.preventDefault();
      const fields = new FormData(event.currentTarget);
      reload({ search: String(fields.get("search") ?? ""), page: 1, pageSize: Number(fields.get("pageSize")) });
    }}>
      <div><label htmlFor="user-search">Username starts with</label>
        <input id="user-search" type="text" name="search" defaultValue={query.search} maxLength={100} aria-describedby="user-search-help" />
        <p id="user-search-help">Ignores case. Symbols are matched literally.</p></div>
      <div><label htmlFor="user-page-size">Per page</label><select id="user-page-size" name="pageSize" defaultValue={query.pageSize}>
        <option value={25}>25</option><option value={50}>50</option><option value={100}>100</option></select></div>
      <Button type="submit">Search</Button>
    </form>}
    {ready && state.items.length > 0 && <UserTable items={state.items} page={state.page} onEdit={open} />}
    {ready && <div className="application-pagination"><div className="actions">
      <Button secondary disabled={state.page === 1} onClick={() => reload({ ...query, page: state.page - 1 })}>Previous</Button>
      <Button secondary disabled={!state.hasNextPage || state.page >= 10000} onClick={() => reload({ ...query, page: state.page + 1 })}>Next</Button>
    </div></div>}
    {state.kind !== "loading" && <div className="actions">
      {state.kind === "expired" && <Button asChild><a href="/bff/login">Sign in</a></Button>}
      <Button secondary onClick={() => reload(restricted ? { search: "", page: 1, pageSize: 25 } : query)}>{state.kind === "unavailable" ? "Try again" : "Reload users"}</Button>
    </div>}
  </section>;
}
