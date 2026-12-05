import { Button } from "../../Components/Button";
import { addressableUser } from "./profile";
import type { components } from "../../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser";

/** Presents the validated directory rows with text states and a keyboard-scrollable viewport. */
export function UserTable({ items, page, onEdit }: { items: components["schemas"]["UserSummary"][]; page: number; onEdit?: (id: string) => void }) {
  return <div className="application-table-scroll" tabIndex={0} role="region" aria-label="User directory table">
    <table className="application-table"><caption className="visually-hidden">Users, page {page}</caption>
      <thead><tr><th scope="col">Username</th><th scope="col">User ID</th><th scope="col">Status</th>{onEdit && <th scope="col">Edit</th>}</tr></thead>
      <tbody>{items.map(user => <tr key={user.id}><td>{user.userName}</td><td className="application-client-id">{user.id}</td><td>{user.enabled ? "Enabled" : "Disabled"}</td>
        {onEdit && <td>{addressableUser(user.id) ? <Button secondary id={"edit-user-" + encodeURIComponent(user.id)} aria-label={"Edit " + user.userName}
          onClick={() => onEdit(user.id)}>Edit</Button> : "Editing unavailable"}</td>}</tr>)}</tbody>
    </table></div>;
}
