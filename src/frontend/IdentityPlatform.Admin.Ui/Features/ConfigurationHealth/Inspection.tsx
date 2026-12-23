import { useRef, useState } from "react";
import { identifier } from "../Audit/client";
import { inspection, states, guidance, reasons } from "./english";
import { Button } from "../../Components/Button";
import type { Item, Query } from "./client";

const rules: NonNullable<Query["rule"]>[] = ["UnsafeRedirect", "MissingPkce", "InvalidScopeReference", "ExpiredCredential", "ExcessiveTokenLifetime"];
export const stamp = (time: number) => new Date(time * 1000).toISOString().replace("T", " ").replace(".000Z", " UTC");

export function Filters({ apply, edit }: { apply: (query: Query) => void; edit: (invalid: boolean) => void }) {
  const field = useRef<HTMLInputElement>(null);
  const [invalid, flag] = useState(false);
  const application = () => field.current?.value.trim().toLowerCase() || undefined;
  function malformed() {
    const value = application();
    return value !== undefined && !identifier(value);
  }
  return <form className="application-filters audit-filters" autoComplete="off" onChange={() => {
    const error = invalid && malformed();
    flag(error); edit(error);
  }} onReset={() => { flag(false); apply({}); }} onSubmit={event => {
    event.preventDefault();
    if (malformed()) { flag(true); edit(true); field.current?.focus(); return; }
    const fields = new FormData(event.currentTarget);
    apply({ application: application(),
      state: states.find(([value]) => value === fields.get("state"))?.[0],
      rule: rules.find(value => value === fields.get("rule")) });
  }}>
    <div><label htmlFor="application">{inspection.id}</label>
      <input ref={field} id="application" name="application" placeholder={inspection.all} spellCheck={false}
        aria-invalid={invalid} aria-describedby={invalid ? "application-help application-error" : "application-help"} />
      <p id="application-help">{inspection.hint}</p>
      {invalid && <p id="application-error" role="alert">{inspection.invalid}</p>}</div>
    <div><label htmlFor="state">{inspection.status}</label><select id="state" name="state">
      <option value="">{inspection.statuses}</option>{states.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
    </select></div>
    <div><label htmlFor="rule">{inspection.rule}</label><select id="rule" name="rule">
      <option value="">{inspection.rules}</option>{rules.map(value => <option key={value} value={value}>
        {value === "ExcessiveTokenLifetime" ? inspection.lifetime : reasons[value]}</option>)}
    </select></div>
    <div className="actions"><Button type="submit">{inspection.apply}</Button>
      <Button type="reset" secondary>{inspection.clear}</Button></div>
  </form>;
}

export function History({ item }: { item: Item }) {
  const { issues, retired } = item;
  if (!issues.length) return null;
  return <details className="health-history">
    <summary aria-describedby={"health-id-" + item.applicationId}>{inspection.history}{issues.length})</summary>
    {issues.map(issue => <section key={issue.reason}>
      <h4>{reasons[issue.reason]} · {issue.resolvedAt !== null ? inspection.resolved : retired ? inspection.archived : inspection.open}</h4>
      {!retired && issue.resolvedAt === null && <p>{guidance[issue.reason]}</p>}
      <dl>
        <dt>{inspection.version}</dt><dd>{issue.version}</dd>
        <dt>{inspection.occurrences}</dt><dd>{issue.occurrences}</dd>
        <dt>{inspection.first}</dt><dd>{stamp(issue.firstSeenAt)}</dd>
        <dt>{inspection.opened}</dt><dd>{stamp(issue.openedAt)}</dd>
        <dt>{inspection.last}</dt><dd>{stamp(issue.lastSeenAt)}</dd>
        {issue.resolvedAt !== null && <><dt>{inspection.resolved}</dt><dd>{stamp(issue.resolvedAt)}</dd></>}
      </dl>
    </section>)}
  </details>;
}
