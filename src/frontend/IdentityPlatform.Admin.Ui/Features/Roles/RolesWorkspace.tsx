import { messages, roles } from "./english";
import { useEffect, useRef, useState } from "react";
import { Button } from "../../Components/Button";
import { DirectorySearch } from "../Collection/DirectorySearch";
import { useCollection } from "../Collection/useCollection";
import type { SessionState } from "../Session/observation";
import type { Query } from "../Collection/observation";
import { observeRoles } from "./observation";
import { readRoles } from "./client";

import { RoleCreationForm } from "./RoleCreationForm";
import { PermissionEditor } from "./PermissionEditor";
import { addressableRole, specialist } from "./permissions";

/** Mounts the role list only during the authenticated browser session. */
export function RolesWorkspace({ session, check }: { session: SessionState; check: () => void }) {
  if (session.kind === "authenticated") return <RolesPanel key={session.subject} expires={session.expires} />;
  const loading = session.kind === "loading";
  return <section className="applications-card" aria-busy={loading}>
    <div role="status"><h2>{loading ? messages.loading : session.kind === "unavailable" ? messages.unavailable : messages.expired}</h2></div>
    {session.kind === "unavailable" ? <Button secondary onClick={check}>{roles.retry}</Button> :
      !loading && <Button asChild><a href="/bff/login">{roles.signIn}</a></Button>}
  </section>;
}

function RolesPanel({ expires }: { expires: number }) {
  const { state, query, check } = useCollection(readRoles, observeRoles);
  const heading = useRef<HTMLHeadingElement>(null);
  const [creating, setCreating] = useState(false);
  const [notice, setNotice] = useState("");
  const [editing, setEditing] = useState<string | null>(null);
  const returnFocus = useRef("");
  const requested = useRef(false);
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
  const openPermissions = (id: string) => {
    returnFocus.current = ready ? "role-permissions-" + encodeURIComponent(id) : "permission-role-id";
    setNotice(""); setEditing(id);
  };
  if (editing) return <PermissionEditor id={editing} expires={expires} finish={() => {
    setEditing(null); requested.current = true; check();
  }} />;
  if (creating) return <RoleCreationForm expires={expires} finish={(message = "") => {
    setCreating(false); setNotice(message); returnFocus.current = message ? "" : "create-role"; requested.current = true; check();
  }} />;
  return <section className="applications-card" aria-labelledby="role-state" aria-busy={state.kind === "loading"}>
    <div role="status" aria-atomic="true">{notice && <p>{notice}</p>}<h2 ref={heading} id="role-state" tabIndex={-1}>
      {ready ? state.items.length ? roles.directory : roles.empty : messages[state.kind]}
    </h2>{ready && <p>{roles.page} {state.page} · {state.items.length} {state.items.length === 1 ? roles.role : roles.roles}</p>}</div>
    {ready && !state.items.length && <p>{query.search ? roles.noMatches : roles.noRoles}</p>}
    {state.kind !== "expired" && <div className="actions"><Button id="create-role" onClick={() => { setNotice(""); setCreating(true); }}>{roles.create}</Button></div>}
    {state.kind === "forbidden" && <KnownRole open={openPermissions} />}
    {!restricted && <DirectorySearch id="role" label={roles.prefix} query={query} onSearch={reload} />}
    {ready && state.items.length > 0 && <div className="application-table-scroll" tabIndex={0} role="region" aria-label={roles.table}>
      <table className="application-table"><caption className="visually-hidden">{roles.caption} {state.page}</caption>
        <thead><tr><th scope="col">{roles.name}</th><th scope="col">{roles.id}</th><th scope="col">{roles.type}</th><th scope="col">{roles.permissions}</th></tr></thead>
        <tbody>{state.items.map(role => <tr key={role.id}><td>{role.name}</td><td id={"role-id-" + encodeURIComponent(role.id)} className="application-client-id">{role.id}</td>
          <td>{role.reserved ? roles.reserved : roles.custom}</td><td>
            {role.reserved && specialist(role.name) && addressableRole(role.id) ? <Button secondary
              aria-describedby={"role-id-" + encodeURIComponent(role.id)} id={"role-permissions-" + encodeURIComponent(role.id)} aria-label={roles.manageFor + role.name}
              onClick={() => openPermissions(role.id)}>{roles.manage}</Button> : role.reserved ? (specialist(role.name) ? roles.unavailable : roles.fixed) : roles.none}
          </td></tr>)}</tbody>
      </table></div>}
    {ready && <div className="application-pagination"><div className="actions">
      <Button secondary disabled={state.page === 1} onClick={() => reload({ ...query, page: state.page - 1 })}>{roles.previous}</Button>
      <Button secondary disabled={!state.hasNextPage || state.page >= 10000} onClick={() => reload({ ...query, page: state.page + 1 })}>{roles.next}</Button>
    </div></div>}
    {state.kind !== "loading" && <div className="actions">
      {state.kind === "expired" && <Button asChild><a href="/bff/login">{roles.signIn}</a></Button>}
      <Button secondary onClick={() => reload(restricted ? { search: "", page: 1, pageSize: 25 } : query)}>{state.kind === "unavailable" ? roles.retry : roles.reload}</Button>
    </div>}
  </section>;
}


function KnownRole({ open }: { open(id: string): void }) {
  const [id, setId] = useState("");
  const invalid = id.length > 0 && !addressableRole(id);
  return <form className="application-editor application-editor-form" autoComplete="off" onSubmit={event => {
    event.preventDefault(); if (addressableRole(id)) open(id);
  }}>
    <label htmlFor="permission-role-id">{roles.id}</label>
    <input id="permission-role-id" maxLength={450} value={id} autoCapitalize="none" spellCheck={false}
      aria-invalid={invalid} aria-describedby={invalid ? "known-role-help known-role-error" : "known-role-help"}
      onChange={event => setId(event.target.value)} />
    <p id="known-role-help">{roles.help}</p>
    {invalid && <p id="known-role-error" className="field-error" role="alert">{roles.invalid}</p>}
    <div className="actions"><Button type="submit" disabled={!addressableRole(id)}>{roles.manage}</Button></div>
  </form>;
}
