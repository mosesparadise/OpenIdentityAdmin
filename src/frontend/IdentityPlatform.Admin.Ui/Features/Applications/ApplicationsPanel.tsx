import { useEffect, useRef, useState } from "react";
import { Button } from "../../Components/Button";
import { addressable } from "./Editor/input";
import { useCollection } from "../Collection/useCollection";
import { readApplications, readRetiredApplications } from "./client";
import { list, pageSummary, resultMessage } from "./listText";
import { observe, type Application } from "./observation";

type Panel = { onDetails?: (id: string) => void; retired?: boolean };
const pageSizes = [25, 50, 100];
const lastPage = 10_000;
const prefixLimit = 100;

/** Recover focus after paging or retry without interrupting the next edit. */
function useResultHeading(loading: boolean) {
  const heading = useRef<HTMLHeadingElement>(null);
  const requested = useRef(false);
  useEffect(() => {
    if (loading || !requested.current) return;
    requested.current = false;
    if (document.activeElement === document.body) heading.current?.focus();
  }, [loading]);
  return { heading, requested };
}

/** Keep edits separate from the query used for paging, recovery and history restoration. */
export function ApplicationsPanel({ onDetails, retired = false }: Panel) {
  const { state, query, check } = useCollection(retired ? readRetiredApplications : readApplications, observe);
  const [search, setSearch] = useState(query.search);
  const [pageSize, setPageSize] = useState(query.pageSize);
  const pending = search !== query.search || pageSize !== query.pageSize;
  const loading = state.kind === "loading";
  const { heading, requested } = useResultHeading(loading);
  const reload: typeof check = next => { requested.current = true; check(next); };
  const { title, description } = resultMessage(state, Boolean(query.search), retired);
  return <section className="applications-card" aria-labelledby="application-state" aria-busy={loading}>
    <div role="status" aria-atomic="true"><h2 id="application-state" ref={heading} tabIndex={-1}>{title}</h2><p>{description}</p></div>
    <form className="application-filters" onSubmit={event => {
      event.preventDefault(); reload({ search, page: 1, pageSize });
    }}>
      <div><label htmlFor="application-search">{list.prefix}</label>
        <input id="application-search" type="text" maxLength={prefixLimit} value={search}
          onChange={event => setSearch(event.target.value)} aria-describedby="application-search-help application-pending" />
        <p id="application-search-help">{list.hint}</p></div>
      <div><label htmlFor="application-page-size">{list.size}</label>
        <select id="application-page-size" value={pageSize} aria-describedby="application-pending" onChange={event => setPageSize(Number(event.target.value))}>
          {pageSizes.map(size => <option key={size} value={size}>{size}</option>)}
        </select></div>
      <Button type="submit">{list.search}</Button>
    </form>
    <div role="status" id="application-pending">{pending && list.pending}</div>
    {state.kind === "ready" && <>
      {state.items.length > 0 && <Results items={state.items} page={state.page} retired={retired} onDetails={onDetails} />}
      <div className="application-pagination"><p>{pageSummary(state.page, state.items.length)}</p><div className="actions">
        <Button secondary disabled={state.page === 1} onClick={() => reload({ ...query, page: state.page - 1 })}>{list.previous}</Button>
        <Button secondary disabled={!state.hasNextPage || state.page >= lastPage} onClick={() => reload({ ...query, page: state.page + 1 })}>{list.next}</Button>
      </div></div>
    </>}
    {!loading && <div className="actions">{state.kind === "expired" && <Button asChild><a href="/bff/login">{list.signIn}</a></Button>}
      <Button secondary onClick={() => reload()}>{state.kind === "unavailable" ? list.retry : list.reload}</Button>
      {state.kind === "forbidden" && <a className="text-link" href="/session">{list.review}</a>}</div>}
  </section>;
}

function Results({ retired = false, items, page, onDetails }: Panel & { items: Application[]; page: number }) {
  return <div className="application-table-scroll" tabIndex={0} role="region" aria-label={retired ? list.retiredTable : list.registeredTable}>
    <table className="application-table"><caption className="visually-hidden">{list.caption(retired, page)}</caption>
      <thead><tr><th scope="col">{list.name}</th><th scope="col">{list.client}</th><th scope="col">{list.type}</th>
        {onDetails && <th scope="col">{list.details}</th>}</tr></thead>
      <tbody>{items.map(item => <tr key={item.id}>
        <td>{item.displayName || list.unnamed}</td><td className="application-client-id">{item.clientId}</td><td>{item.clientType || list.unspecified}</td>
        {onDetails && <td>{addressable(item.id)
          ? <Button secondary onClick={() => onDetails(item.id)} aria-label={list.viewFor(item.clientId)}>{list.view}</Button>
          : list.unavailable}</td>}
      </tr>)}</tbody>
    </table>
  </div>;
}
