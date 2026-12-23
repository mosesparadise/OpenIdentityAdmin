import { useLayoutEffect, useRef, useState } from "react";
import { Button } from "../../Components/Button";
import { validText } from "../Collection/observation";
import type { Query } from "./client";
import { access } from "./english";

const maximumRange = 31 * 86_400_000;

function readFilters(form: HTMLFormElement) {
  const data = new FormData(form);
  const field = (key: string) => data.get(key)?.toString().trim() || undefined;
  const utc = (key: string) => field(key) ? field(key) + "T00:00:00Z" : undefined;
  return { user: field("user"), application: field("application"), status: field("status"), from: utc("from"), until: utc("until") };
}

function invalidDates({ from, until }: Query) {
  if (!from && !until) return false;
  if (!from || !until) return true;
  const span = Date.parse(until) - Date.parse(from);
  return !(span > 0 && span <= maximumRange);
}

/** A draft never changes the continuation or the filters for the currently displayed page. */
export function AccessFilters({ local, query, reload }: { local: boolean; query: Query; reload(query: Query): void }) {
  const [pending, setPending] = useState(false);
  const [invalid, setInvalid] = useState(false);
  const form = useRef<HTMLFormElement>(null);
  useLayoutEffect(() => {
    form.current?.reset();
    setPending(false);
    setInvalid(false);
  }, [query]);
  const guidance = invalid ? "access-help access-error" : "access-help";
  return <>
    <form ref={form} key={JSON.stringify(query)} className="application-filters access-search" autoComplete="off"
      onChange={event => {
        const draft = readFilters(event.currentTarget);
        setPending(Object.entries(draft).some(([key, value]) => query[key as keyof Query] !== value));
        if (invalid) setInvalid(invalidDates(draft));
      }}
      onSubmit={event => {
        event.preventDefault();
        const next = readFilters(event.currentTarget);
        if (invalidDates(next)) {
          setInvalid(true);
          event.currentTarget.querySelector<HTMLInputElement>(next.from ? "#until" : "#from")?.focus();
          return;
        }
        reload(next);
      }}>
      <div><label htmlFor="user">{access.user}</label><input id="user" name="user" defaultValue={query.user} maxLength={450} /></div>
      {!local && <div><label htmlFor="application">{access.client}</label><input id="application" name="application" defaultValue={query.application} maxLength={256} /></div>}
      <div><label htmlFor="status">{access.status}</label><input id="status" name="status" defaultValue={query.status} placeholder={local ? access.open : access.valid} maxLength={256} /></div>
      <div><label htmlFor="from">{access.from}</label><input id="from" type="date" aria-invalid={invalid} aria-describedby={guidance} name="from" defaultValue={query.from?.slice(0, 10)} /></div>
      <div><label htmlFor="until">{access.until}</label><input id="until" type="date" aria-invalid={invalid} aria-describedby={guidance} name="until" defaultValue={query.until?.slice(0, 10)} /></div>
      <Button type="submit">{access.apply}</Button>
      <Button type="button" secondary onClick={() => reload({})}>{access.reset}</Button>
    </form>
    <p id="access-help">{access.hint}</p>
    {invalid && <p id="access-error" role="alert">{access.dates}</p>}
    <p id="access-pending" role="status">{pending && access.pending}</p>
  </>;
}

/** Subject review uses an exact identifier independently of directory filters. */
export function SubjectSearch({ review }: { review(id: string): void }) {
  const field = useRef<HTMLInputElement>(null);
  const [invalid, setInvalid] = useState(false);
  return <form className="application-filters" autoComplete="off" onSubmit={event => {
    event.preventDefault();
    const id = field.current?.value;
    if (!validText(id, 450)) { setInvalid(true); field.current?.focus(); return; }
    review(id);
  }}>
    <div><label htmlFor="subject">{access.reviewId}</label>
      <input ref={field} id="subject" name="subject" required maxLength={450} autoCapitalize="none" spellCheck={false}
        aria-invalid={invalid} aria-describedby={invalid ? "subject-error" : undefined}
        onChange={event => { if (invalid) setInvalid(!validText(event.target.value, 450)); }} />
      {invalid && <p id="subject-error" role="alert">{access.invalid}</p>}</div>
    <Button secondary type="submit">{access.review}</Button>
  </form>;
}
