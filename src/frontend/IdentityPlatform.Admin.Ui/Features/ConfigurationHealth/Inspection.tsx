import { Button } from "../../Components/Button";
import { type Issue, type Query, reasons } from "./client";

const states: [NonNullable<Query["state"]>, string][] = [
  ["open", "Open findings"], ["resolved", "Resolved history"], ["unevaluated", "Not checked"],
  ["interrupted", "Interrupted"], ["running", "In progress"], ["clean", "No open findings"], ["retired", "Retired"]
];
const rules: NonNullable<Query["rule"]>[] = ["UnsafeRedirect", "MissingPkce", "InvalidScopeReference", "ExpiredCredential", "ExcessiveTokenLifetime"];
export const stamp = (time: number) => new Date(time * 1000).toISOString().replace("T", " ").replace(".000Z", " UTC");

export function Filters({ apply, edit }: { apply: (query: Query) => void; edit: () => void }) {
  return <form className="application-filters audit-filters" autoComplete="off" onChange={edit} onSubmit={event => {
    event.preventDefault();
    const fields = new FormData(event.currentTarget);
    apply({ application: String(fields.get("application")).trim().toLowerCase() || undefined,
      state: states.find(([value]) => value === fields.get("state"))?.[0],
      rule: rules.find(value => value === fields.get("rule")) });
  }}>
    <div><label htmlFor="application">Application ID</label>
      <input id="application" name="application" placeholder="All applications" spellCheck={false} /></div>
    <div><label htmlFor="state">Health status</label><select id="state" name="state">
      <option value="">All statuses</option>{states.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
    </select></div>
    <div><label htmlFor="rule">Rule history</label><select id="rule" name="rule">
      <option value="">All rules</option>{rules.map(value => <option key={value} value={value}>
        {value === "ExcessiveTokenLifetime" ? "Token lifetime" : reasons[value]}</option>)}
    </select></div>
    <div className="actions"><Button type="submit">Apply filters</Button>
      <Button type="reset" secondary onClick={() => apply({})}>Clear filters</Button></div>
  </form>;
}

const guidance: Record<Issue["reason"], string> = {
  UnsafeRedirect: "Review the sign-in and sign-out redirect addresses.",
  MissingPkce: "Require proof key for code exchange for this client.",
  InvalidScopeReference: "Review assigned scopes and their availability.",
  ExpiredCredential: "Replace the expired credential through the approved application workflow.",
  ExcessiveTokenLifetime: "Review token lifetimes against the issuer limits.",
  InvalidTokenLifetime: "Check the format and duration of the configured token lifetimes."
};

export function History({ issues }: { issues: Issue[] }) {
  if (!issues.length) return null;
  return <details className="health-history">
    <summary>Finding history ({issues.length})</summary>
    {issues.map(issue => <section key={issue.reason}>
      <h4>{reasons[issue.reason]} · {issue.resolvedAt === null ? "Open" : "Resolved"}</h4>
      {issue.resolvedAt === null && <p>{guidance[issue.reason]}</p>}
      <dl>
        <dt>Rule version</dt><dd>{issue.version}</dd>
        <dt>Occurrences</dt><dd>{issue.occurrences}</dd>
        <dt>First seen</dt><dd>{stamp(issue.firstSeenAt)}</dd>
        <dt>Last opened</dt><dd>{stamp(issue.openedAt)}</dd>
        <dt>Last seen</dt><dd>{stamp(issue.lastSeenAt)}</dd>
        {issue.resolvedAt !== null && <><dt>Resolved</dt><dd>{stamp(issue.resolvedAt)}</dd></>}
      </dl>
    </section>)}
  </details>;
}
