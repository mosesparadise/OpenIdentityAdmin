import { Button } from "../../Components/Button";
import { addressableUser } from "./profile";
import type { components } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";

/** Presents the validated directory rows with text states and a keyboard-scrollable viewport. */
export function UserTable({ items, page, onEdit, onRoles, onClaims, onDisable, onUnlock, onRecover, onDelete }: { onDelete?: (id: string) => void; onClaims?: (id: string) => void; onRecover?: (id: string) => void; onUnlock?: (id: string) => void; items: components["schemas"]["UserSummary"][]; page: number; onEdit?: (id: string) => void; onRoles?: (id: string) => void; onDisable?: (id: string) => void }) {
  return <div className="application-table-scroll" tabIndex={0} role="region" aria-label="User directory table">
    <table className="application-table"><caption className="visually-hidden">Users, page {page}</caption>
      <thead><tr><th scope="col">Username</th><th scope="col">User ID</th><th scope="col">Status</th>{onEdit && <th scope="col">Edit</th>}{onRoles && <th scope="col">Roles</th>}{onClaims && <th scope="col">Claims</th>}{onDisable && <th scope="col">Disable</th>}{onUnlock && <th scope="col">Unlock</th>}{onRecover && <th scope="col">Recovery</th>}{onDelete && <th scope="col">Delete</th>}</tr></thead>
      <tbody>{items.map(user => <tr key={user.id}><td>{user.userName}</td><td className="application-client-id">{user.id}</td><td>{user.enabled ? "Enabled" : "Disabled"}</td>
        {onEdit && <td>{addressableUser(user.id) ? <Button secondary id={"edit-user-" + encodeURIComponent(user.id)} aria-label={"Edit " + user.userName}
          onClick={() => onEdit(user.id)}>Edit</Button> : "Editing unavailable"}</td>}
        {onRoles && <td>{addressableUser(user.id) ? <Button secondary id={"user-roles-" + encodeURIComponent(user.id)} aria-label={"Manage roles for " + user.userName}
          onClick={() => onRoles(user.id)}>Manage roles</Button> : "Unavailable"}</td>}
        {onClaims && <td>{addressableUser(user.id) ? <Button secondary id={"user-claims-" + encodeURIComponent(user.id)} aria-label={"Manage claims for " + user.userName}
          onClick={() => onClaims(user.id)}>Manage claims</Button> : "Unavailable"}</td>}
        {onDisable && <td>{user.enabled && addressableUser(user.id) && <Button secondary id={"disable-user-" + encodeURIComponent(user.id)}
          aria-label={"Disable " + user.userName} onClick={() => onDisable(user.id)}>Disable</Button>}</td>}
        {onUnlock && <td>{user.enabled && addressableUser(user.id) && <Button secondary id={"unlock-user-" + encodeURIComponent(user.id)}
          aria-label={"Unlock " + user.userName} onClick={() => onUnlock(user.id)}>Unlock</Button>}</td>}
        {onRecover && <td>{user.enabled && addressableUser(user.id) && <Button secondary id={"recover-user-" + encodeURIComponent(user.id)}
          aria-label={"Request recovery for " + user.userName} onClick={() => onRecover(user.id)}>Request recovery</Button>}</td>}
        {onDelete && <td>{addressableUser(user.id) && <Button secondary id={"delete-user-" + encodeURIComponent(user.id)}
          aria-label={"Delete " + user.userName} onClick={() => onDelete(user.id)}>Delete</Button>}</td>}</tr>)}</tbody>
    </table></div>;
}
