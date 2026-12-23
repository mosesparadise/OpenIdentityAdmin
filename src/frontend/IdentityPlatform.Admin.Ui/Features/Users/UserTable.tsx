import { table } from "./english";
import { Button } from "../../Components/Button";
import { addressableUser } from "./profile";
import type { components } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";

/** Presents the validated directory rows with text states and a keyboard-scrollable viewport. */
export function UserTable({ items, page, onEdit, onRoles, onClaims, onDisable, onUnlock, onRecover, onDelete }: { onDelete?: (id: string) => void; onClaims?: (id: string) => void; onRecover?: (id: string) => void; onUnlock?: (id: string) => void; items: components["schemas"]["UserSummary"][]; page: number; onEdit?: (id: string) => void; onRoles?: (id: string) => void; onDisable?: (id: string) => void }) {
  return <div className="application-table-scroll" tabIndex={0} role="region" aria-label={table.region}>
    <table className="application-table"><caption className="visually-hidden">{table.caption} {page}</caption>
      <thead><tr><th scope="col">{table.name}</th><th scope="col">{table.id}</th><th scope="col">{table.status}</th>{onEdit && <th scope="col">{table.edit}</th>}{onRoles && <th scope="col">{table.roles}</th>}{onClaims && <th scope="col">{table.claims}</th>}{onDisable && <th scope="col">{table.disable}</th>}{onUnlock && <th scope="col">{table.unlock}</th>}{onRecover && <th scope="col">{table.recovery}</th>}{onDelete && <th scope="col">{table.delete}</th>}</tr></thead>
      <tbody>{items.map(user => <tr key={user.id}><td>{user.userName}</td><td className="application-client-id" id={"directory-user-" + encodeURIComponent(user.id)}>{user.id}</td><td>{user.enabled ? table.enabled : table.disabled}</td>
        {onEdit && <td>{addressableUser(user.id) ? <Button secondary aria-describedby={"directory-user-" + encodeURIComponent(user.id)} id={"edit-user-" + encodeURIComponent(user.id)} aria-label={table.editFor + user.userName}
          onClick={() => onEdit(user.id)}>{table.edit}</Button> : table.noEdit}</td>}
        {onRoles && <td>{addressableUser(user.id) ? <Button secondary aria-describedby={"directory-user-" + encodeURIComponent(user.id)} id={"user-roles-" + encodeURIComponent(user.id)} aria-label={table.rolesFor + user.userName}
          onClick={() => onRoles(user.id)}>{table.manageRoles}</Button> : table.unavailable}</td>}
        {onClaims && <td>{addressableUser(user.id) ? <Button secondary aria-describedby={"directory-user-" + encodeURIComponent(user.id)} id={"user-claims-" + encodeURIComponent(user.id)} aria-label={table.claimsFor + user.userName}
          onClick={() => onClaims(user.id)}>{table.manageClaims}</Button> : table.unavailable}</td>}
        {onDisable && <td>{user.enabled && addressableUser(user.id) && <Button secondary aria-describedby={"directory-user-" + encodeURIComponent(user.id)} id={"disable-user-" + encodeURIComponent(user.id)}
          aria-label={table.disableFor + user.userName} onClick={() => onDisable(user.id)}>{table.disable}</Button>}</td>}
        {onUnlock && <td>{user.enabled && addressableUser(user.id) && <Button secondary aria-describedby={"directory-user-" + encodeURIComponent(user.id)} id={"unlock-user-" + encodeURIComponent(user.id)}
          aria-label={table.unlockFor + user.userName} onClick={() => onUnlock(user.id)}>{table.unlock}</Button>}</td>}
        {onRecover && <td>{user.enabled && addressableUser(user.id) && <Button secondary aria-describedby={"directory-user-" + encodeURIComponent(user.id)} id={"recover-user-" + encodeURIComponent(user.id)}
          aria-label={table.requestFor + user.userName} onClick={() => onRecover(user.id)}>{table.request}</Button>}</td>}
        {onDelete && <td>{addressableUser(user.id) && <Button secondary aria-describedby={"directory-user-" + encodeURIComponent(user.id)} id={"delete-user-" + encodeURIComponent(user.id)}
          aria-label={table.deleteFor + user.userName} onClick={() => onDelete(user.id)}>{table.delete}</Button>}</td>}</tr>)}</tbody>
    </table></div>;
}
