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

const messages = {
  loading: "Loading roles…", expired: "Sign in to view roles",
  forbidden: "Role access is restricted", unavailable: "Roles are unavailable"
};

/** Mounts the role list only during the authenticated browser session. */
export function RolesWorkspace({ session, check }: { session: SessionState; check: () => void }) {
  if (session.kind === "authenticated") return <RolesPanel key={session.subject} expires={session.expires} />;
  const loading = session.kind === "loading";
  return <section className="applications-card" aria-busy={loading}>
    <div role="status"><h2>{loading ? messages.loading : session.kind === "unavailable" ? messages.unavailable : messages.expired}</h2></div>
    {session.kind === "unavailable" ? <Button secondary onClick={check}>Try again</Button> :
      !loading && <Button asChild><a href="/bff/login">Sign in</a></Button>}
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
      {ready ? state.items.length ? "Role directory" : "No matching roles" : messages[state.kind]}
    </h2>{ready && <p>Page {state.page} · {state.items.length} {state.items.length === 1 ? "role" : "roles"}</p>}</div>
    {state.kind !== "expired" && <div className="actions"><Button id="create-role" onClick={() => { setNotice(""); setCreating(true); }}>Create role</Button></div>}
    {state.kind === "forbidden" && <KnownRole open={openPermissions} />}
    {!restricted && <DirectorySearch id="role" label="Role name starts with" query={query} onSearch={reload} />}
    {ready && state.items.length > 0 && <div className="application-table-scroll" tabIndex={0} role="region" aria-label="Role directory table">
      <table className="application-table"><caption className="visually-hidden">Roles, page {state.page}</caption>
        <thead><tr><th scope="col">Role name</th><th scope="col">Role ID</th><th scope="col">Type</th><th scope="col">Permissions</th></tr></thead>
        <tbody>{state.items.map(role => <tr key={role.id}><td>{role.name}</td><td className="application-client-id">{role.id}</td>
          <td>{role.reserved ? "Reserved" : "Custom"}</td><td>
            {role.reserved && specialist(role.name) && addressableRole(role.id) ? <Button secondary
              id={"role-permissions-" + encodeURIComponent(role.id)} aria-label={"Manage permissions for " + role.name}
              onClick={() => openPermissions(role.id)}>Manage permissions</Button> : role.reserved ? "Fixed bundle" : "No product permissions"}
          </td></tr>)}</tbody>
      </table></div>}
    {ready && <div className="application-pagination"><div className="actions">
      <Button secondary disabled={state.page === 1} onClick={() => reload({ ...query, page: state.page - 1 })}>Previous</Button>
      <Button secondary disabled={!state.hasNextPage || state.page >= 10000} onClick={() => reload({ ...query, page: state.page + 1 })}>Next</Button>
    </div></div>}
    {state.kind !== "loading" && <div className="actions">
      {state.kind === "expired" && <Button asChild><a href="/bff/login">Sign in</a></Button>}
      <Button secondary onClick={() => reload(restricted ? { search: "", page: 1, pageSize: 25 } : query)}>{state.kind === "unavailable" ? "Try again" : "Reload roles"}</Button>
    </div>}
  </section>;
}


function KnownRole({ open }: { open(id: string): void }) {
  const [id, setId] = useState("");
  return <form className="application-editor application-editor-form" autoComplete="off" onSubmit={event => {
    event.preventDefault(); if (addressableRole(id)) open(id);
  }}>
    <label htmlFor="permission-role-id">Role ID</label>
    <input id="permission-role-id" maxLength={450} value={id} onChange={event => setId(event.target.value)} />
    <div className="actions"><Button type="submit" disabled={!addressableRole(id)}>Manage permissions</Button></div>
  </form>;
}
