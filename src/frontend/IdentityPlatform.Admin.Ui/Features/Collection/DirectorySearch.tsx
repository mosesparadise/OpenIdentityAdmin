import { useState } from "react";
import { Button } from "../../Components/Button";
import { filters } from "./english";
import type { Query } from "./observation";

/** Separates unsent changes from the submitted prefix and page size. Keep search text outside announcements. */
export function DirectorySearch({ id, label, query, onSearch }: { id: string; label: string; query: Query; onSearch: (next: Query) => void }) {
  const [search, setSearch] = useState(query.search);
  const [pageSize, setPageSize] = useState(query.pageSize);
  const pending = search !== query.search || pageSize !== query.pageSize;
  const feedback = id + "-pending";
  return <form className="application-filters" autoComplete="off" onSubmit={event => {
      event.preventDefault();
      onSearch({ search, page: 1, pageSize });
    }}>
      <div><label htmlFor={id + "-search"}>{label}</label>
        <input id={id + "-search"} type="text" name="search" value={search} onChange={event => setSearch(event.target.value)}
          maxLength={100} aria-describedby={id + "-search-help " + feedback} />
        <p id={id + "-search-help"}>{filters.literal}</p>
        {pending && <p>{filters.applied} · {query.search ? <bdi className="application-client-id">{query.search}</bdi> : filters.all} · {query.pageSize}</p>}
        <p id={feedback} role="status">{pending && filters.pending}</p></div>
      <div><label htmlFor={id + "-page-size"}>{filters.pageSize}</label>
        <select id={id + "-page-size"} name="pageSize" value={pageSize} aria-describedby={feedback}
          onChange={event => setPageSize(Number(event.target.value))}>
          <option value={25}>25</option><option value={50}>50</option><option value={100}>100</option>
        </select></div>
      <Button type="submit">{filters.apply}</Button>
      {query.search && <Button secondary type="button" onClick={() => {
        setSearch(""); setPageSize(query.pageSize); onSearch({ ...query, search: "", page: 1 });
      }}>{filters.clear}</Button>}
    </form>;
}
