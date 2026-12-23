import { useState } from "react";
import { Button } from "../../Components/Button";
import { entries, labels, workspace as text } from "./english";
import type { Kind, Page } from "./input";

/** Separates a draft prefix from the query that produced the current page. */
export function CatalogueList({ kind, page, search, reload, create, view }: {
  kind: Kind; page: Page; search: string; reload: (prefix: string, page?: number) => void;
  create: () => void; view: (id: string) => void;
}) {
  const [prefix, setPrefix] = useState(search);
  const entry = entries[kind];
  const last = Number(page.page) >= 10000;
  return <>
    <div className="application-create-bar"><Button onClick={create}>{entry.create}</Button></div>
    <form className="catalogue-search" onSubmit={event => { event.preventDefault(); reload(prefix); }}>
      <label htmlFor="catalogue-search">{text.prefix}</label>
      <div className="actions">
        <input id="catalogue-search" aria-describedby="catalogue-current" value={prefix} maxLength={100} onChange={event => setPrefix(event.target.value)} />
        <Button type="submit" secondary>{text.search}</Button>
        {search && <Button type="button" secondary onClick={() => reload("")}>{text.clear}</Button>}
      </div>
    </form>
    <div id="catalogue-current" role="status">
      {search ? <>{text.applied} <bdi className="application-client-id">{search}</bdi></> : text.all}
      {prefix !== search && <p>{text.changed}</p>}
      {!page.items.length && <p>{search ? entry.noMatch : entry.empty}</p>}
      {last && page.hasMore && <p>{text.limit}</p>}
    </div>
    {!!page.items.length && <ul className="catalogue-list">{page.items.map(item => <li key={item.id}>
      <div><strong><bdi>{item.displayName}</bdi></strong><span id={`catalogue-item-${item.id}`}><bdi>{item.name}</bdi></span>
        <span className="catalogue-status">{item.enabled ? labels.enabled : text.disabled}</span></div>
      <Button secondary aria-describedby={`catalogue-item-${item.id}`} onClick={() => view(item.id)}>{text.view} {item.displayName}</Button>
    </li>)}</ul>}
    <div className="actions">
      <Button secondary disabled={page.page === 1} onClick={() => reload(search, Number(page.page) - 1)}>{text.previous}</Button>
      <span>{text.page} {page.page}</span>
      <Button secondary disabled={last || !page.hasMore} onClick={() => reload(search, Number(page.page) + 1)}>{text.next}</Button>
    </div>
  </>;
}
