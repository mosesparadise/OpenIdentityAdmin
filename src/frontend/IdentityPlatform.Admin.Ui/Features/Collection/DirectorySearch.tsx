import { Button } from "../../Components/Button";
import type { Query } from "./observation";

/** Submits a literal prefix and page size, starting the next observation on the first page. */
export function DirectorySearch({ id, label, query, onSearch }: { id: string; label: string; query: Query; onSearch: (next: Query) => void }) {
  return <form className="application-filters" autoComplete="off" onSubmit={event => {
      event.preventDefault();
      const fields = new FormData(event.currentTarget);
      onSearch({ search: String(fields.get("search") ?? ""), page: 1, pageSize: Number(fields.get("pageSize")) });
    }}>
      <div><label htmlFor={id + "-search"}>{label}</label>
        <input id={id + "-search"} type="text" name="search" defaultValue={query.search} maxLength={100} aria-describedby={id + "-search-help"} />
        <p id={id + "-search-help"}>Ignores case. Symbols are matched literally.</p></div>
      <div><label htmlFor={id + "-page-size"}>Per page</label><select id={id + "-page-size"} name="pageSize" defaultValue={query.pageSize}>
        <option value={25}>25</option><option value={50}>50</option><option value={100}>100</option></select></div>
      <Button type="submit">Search</Button>
    </form>;
}
