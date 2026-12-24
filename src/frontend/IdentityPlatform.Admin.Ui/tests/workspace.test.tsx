import assert from "node:assert/strict";
import { renderToStaticMarkup } from "react-dom/server";
import { App, Workspace } from "../Features/Shell/App";

function render(pathname: string) {
  Object.assign(globalThis, { window: { location: { pathname } }, document: {} });
  return renderToStaticMarkup(<App documentation={false} />);
}

assert.match(render("/"), /class="overview-grid"/);
const access = render("/grants");
assert.ok(!access.includes('class="overview-grid"'), "Overview content leaked onto the Access screen");
assert.match(access, /href="\/grants" aria-current="page"/);
assert.equal(access.match(/aria-current="page"/g)?.length, 1);
assert.match(render("/retired-applications"), /<h1 tabindex="-1">Retired applications<\/h1>/);

function home(signedIn: boolean, documentation = false) {
  const state = signedIn ? { kind: "authenticated" as const, subject: "fixture", expires: Date.now() + 60000 } :
    { kind: "anonymous" as const };
  Object.assign(globalThis, { window: { location: { pathname: "/" } }, document: {} });
  return renderToStaticMarkup(<Workspace state={state} check={() => {}} documentation={documentation} />);
}

assert.doesNotMatch(home(true), /Sign in to view your account/);
assert.match(home(false), /passkey/);
assert.doesNotMatch(home(false, true), /href="\/(docs|audit|key-inventory)/);
assert.doesNotMatch(home(true), /href="\/docs/);
assert.match(home(true, true), /href="\/docs\/scalar\//);
assert.match(home(true, true), /href="\/docs\/swagger\//);

const shell = home(false);
assert.match(shell, /aria-label="OpenIdentityAdmin home"/);
assert.match(shell, /aria-label="Appearance"/);
assert.match(shell, /aria-controls="workspace-navigation"/);
assert.match(shell, /href="#main">Skip to content/);
for (const [key, name] of Object.entries({ system: "System", light: "Light", dark: "Dark" })) {
  assert.match(shell, new RegExp(`value="${key}"[^>]*>${name}</option>`));
}

import { SessionPanel } from "../Features/Session/SessionPanel";
import type { SessionState } from "../Features/Session/observation";
function panel(state: SessionState) {
  return renderToStaticMarkup(<SessionPanel state={state} detail check={() => {}} />);
}

for (const [kind, title] of [
  ["loading", "Checking your session…"], ["unavailable", "We couldn’t check your session"],
  ["elapsed", "Your last checked session has expired"], ["anonymous", "Not signed in"]
] as const) {
  const view = panel({ kind });
  assert.ok(view.includes(title));
  assert.ok(view.includes(`aria-busy="${kind === "loading"}"`));
  assert.ok(!view.includes('class="account-id"'));
  assert.ok(!view.includes('href="/bff/logout"'));
}
assert.match(panel({ kind: "anonymous" }), /registered passkey/);
const live = panel({ kind: "authenticated", subject: "fixture", expires: Date.now() + 60000 });
assert.match(live, /You’re signed in/);
assert.match(live, /class="account-id">fixture</);

for (const state of ["unavailable", "elapsed", "loading"] as const) {
  const view = panel({ kind: state });
  assert.match(view, /<h2[^>]*tabindex="-1"[^>]*id="session-state"/i);
  assert.ok(view.includes(state === "unavailable" ? "Check again" : "Check session"));
  assert.equal(view.includes('disabled=""'), state === "loading");
}
assert.match(live, /href="\/bff\/logout"/);
assert.match(live, /Session valid until/);
assert.match(home(true), /View session/);

import { pages, introductions, overview, shell as labels } from "../Features/Shell/english";
import { actions, messages } from "../Features/Session/english";

function requireEnglish(group: object) {
  for (const value of Object.values(group)) {
    if (typeof value === "object") requireEnglish(value);
    else if (typeof value === "function") assert.ok(value("Fixture").includes("Fixture"));
    else assert.ok(typeof value === "string" && value.trim().length > 0);
  }
}
requireEnglish({ pages, introductions, overview, labels, actions, messages });

import { menuAfterResize } from "../Features/Shell/useNavigation";

// Enter can open the menu before a queued mobile breakpoint notification arrives.
assert.equal(menuAfterResize(true, false, true), true);
assert.equal(menuAfterResize(true, false, false), false);
assert.equal(menuAfterResize(true, true, false), true);
assert.equal(menuAfterResize(false, true, true), false);

import { ApplicationsWorkspace } from "../Features/Applications/Editor/ApplicationsWorkspace";

function entry(session: SessionState, retired = false) {
  return renderToStaticMarkup(<ApplicationsWorkspace session={session} retired={retired} />);
}

const active = { kind: "authenticated", subject: "fixture", expires: Date.now() + 60000 } as const;
for (const [kind, hint] of [
  ["loading", "Checking your session before you can create"],
  ["anonymous", "Sign in to create an application."],
  ["elapsed", "Check your session again before creating"],
  ["unavailable", "Unable to verify your session"]
] as const) {
  const view = entry({ kind });
  assert.ok(view.includes(hint), kind);
  assert.match(view, /<button[^>]*disabled=""[^>]*>Create application<\/button>/);
  assert.match(view, /aria-describedby="create-help"/);
  assert.match(view, /id="create-help"/);
}
const available = entry(active);
assert.match(available, /Loading applications…/);
assert.match(available, /Your current permissions are checked when you submit/);
assert.doesNotMatch(available, /<button[^>]*disabled=""[^>]*>Create application/);
assert.doesNotMatch(entry(active, true), /create-help|Create application/);

import { CreateForm } from "../Features/Applications/Editor/CreateForm";

const form = renderToStaticMarkup(<CreateForm submit={async () => ({})} cancel={() => {}} />);
assert.match(form, /<select[^>]*id="editor-profile"[^>]*aria-describedby="editor-profile-help"/);
assert.ok(form.indexOf('id="editor-profile-help"') < form.indexOf('id="editor-clientId"'));
assert.match(form, /id="editor-profile-help"[^>]*>[^<]*server/);
assert.deepEqual([...form.matchAll(/<option value="([^"]+)"/g)].map(m => m[1]),
  ["web", "par-web", "keyed-web", "machine", "keyed-machine", "browser", "native", "device"]);
assert.match(form, /generated secret is shown once/);

import { changeProfile } from "../Features/Applications/Editor/profileChange";
import { emptyDraft } from "../Features/Applications/Editor/input";

const entered = {
  clientId: "fixture-id", displayName: "fixture-name", redirectUris: "fixture-callback",
  postLogoutRedirectUri: "fixture-return", credentialExpiresAt: "fixture-expiry", origins: "fixture-origin",
  kid: "fixture-key", modulus: "fixture-modulus", exponent: "fixture-exponent"
};
for (const profile of ["web", "par-web", "keyed-web", "machine", "keyed-machine", "browser", "native", "device"] as const) {
  const { draft, notice } = changeProfile(Object.freeze(entered), profile);
  const hasCallbacks = ["web", "par-web", "keyed-web", "browser", "native"].includes(profile);
  assert.equal(draft.clientId, entered.clientId);
  assert.equal(draft.displayName, entered.displayName);
  assert.equal(draft.redirectUris, hasCallbacks ? entered.redirectUris : "");
  for (const field of ["postLogoutRedirectUri", "credentialExpiresAt", "origins", "kid", "modulus", "exponent"] as const)
    assert.equal(draft[field], "");
  assert.equal(notice.includes("HTTPS callbacks"), !hasCallbacks);
  assert.match(notice, /sign-out return URL.*credential expiry.*browser origins.*public key details/);
  assert.doesNotMatch(notice, /fixture/);
  assert.equal(changeProfile(emptyDraft, profile).notice, "");
}
assert.equal(changeProfile({ ...emptyDraft, origins: "fixture-origin" }, "web").notice,
  "Changing the application type cleared browser origins.");

import { CreateFields } from "../Features/Applications/Editor/CreateForm";

for (const mode of ["create", "clone", "replace", "edit"] as const) {
  const rendered = renderToStaticMarkup(<CreateFields mode={mode} draft={emptyDraft} setDraft={() => {}}
    errors={mode === "clone" ? { confirmed: "Review" } : {}} summary={{ current: null }} />);
  assert.equal(rendered.includes('for="editor-clientId"'), mode === "create" || mode === "clone");
  assert.equal(rendered.includes('placeholder="https://app.example/callback"'), mode !== "replace");
  assert.equal(rendered.includes("Secret expiry (UTC)"), mode !== "edit");
  assert.equal(rendered.includes("Confirm cloning: Review"), mode === "clone");
}
const keyForm = renderToStaticMarkup(<CreateFields keyed draft={emptyDraft} errors={{ credentialExpiresAt: "Review" }}
  setDraft={() => {}} summary={{ current: null }} />);
assert.match(keyForm, /Key expiry \(UTC\): Review/);
assert.match(keyForm, /for="editor-credentialExpiresAt">Key expiry \(UTC\)/);
assert.doesNotMatch(keyForm, /Secret expiry/);

import { checkRegistration } from "../Features/Applications/Editor/input";

const sameUrl = "https://app.example/callback";
const invalidDraft = { ...emptyDraft, redirectUris: sameUrl, postLogoutRedirectUri: sameUrl };
const issues = checkRegistration(invalidDraft, "web", 0).errors;
assert.ok(issues.postLogoutRedirectUri && issues.clientId && issues.displayName);
const correctedDraft = { ...invalidDraft, redirectUris: "https://app.example/return", clientId: "valid" };
const remaining = checkRegistration(correctedDraft, "web", 0).errors;
assert.deepEqual(Object.keys(remaining), ["displayName", "credentialExpiresAt"]);
const corrected = renderToStaticMarkup(<CreateFields draft={correctedDraft} errors={remaining}
  setDraft={() => {}} summary={{ current: null }} />);
assert.doesNotMatch(corrected, /href="#editor-(clientId|postLogoutRedirectUri)"/);
for (const field of Object.keys(remaining)) {
  assert.ok(corrected.includes('href="#editor-' + field + '"'));
  assert.ok(corrected.includes('aria-describedby="editor-' + field + '-help editor-' + field + '-error"'));
}

import { WorkingView } from "../Features/Applications/Editor/WorkingView";
import { pending } from "../Features/Applications/Editor/english";

for (const operation of Object.keys(pending) as (keyof typeof pending)[]) {
  const waiting = renderToStaticMarkup(<WorkingView operation={operation} heading={null} stop={() => {}} />);
  assert.match(waiting, /<h2[^>]*tabindex="-1"[^>]*aria-describedby="editor-progress editor-stop-help"/i);
  assert.match(waiting, /<button[^>]*aria-describedby="editor-stop-help"[^>]*>Stop waiting<\/button>/);
  assert.ok(waiting.includes('id="editor-progress"') && waiting.includes('id="editor-stop-help"'));
  assert.equal(waiting.includes("may still take effect"), operation !== "read");
  assert.equal(waiting.includes("Creating application…"), operation.startsWith("create"));
  assert.equal(waiting.includes("one-time secret"), operation === "create");
}

import { ProblemView } from "../Features/Applications/Editor/ProblemView";

for (const outcome of ["unknown", "key-unknown", "native-unknown", "browser-unknown", "device-unknown", "not-sent"] as const) {
  const markup = renderToStaticMarkup(<ProblemView state={{ kind: "problem", reason: "unavailable", outcome }} />);
  assert.match(markup, /<h2[^>]*aria-describedby="editor-problem-help">Review application status<\/h2>/);
  const help = markup.split('id="editor-problem-help">')[1].split("</div>")[0];
  assert.match(help, /confirm the requested operation/);
  assert.match(help, outcome === "not-sent" ? /No creation request/ : /may have been created.*Check the applications list/);
  assert.equal(help.includes("undisplayed secret"), outcome === "unknown");
}
const cloneRecovery = renderToStaticMarkup(<ProblemView state={{
  kind: "problem", reason: "expired", outcome: "unknown", target: { action: "clone", id: "source", clientId: "fixture-id" }
}} />);
assert.match(cloneRecovery, /id="editor-problem-help".*<\/div><p>Submitted client ID <bdi>fixture-id<\/bdi>/);
assert.doesNotMatch(cloneRecovery.split('id="editor-problem-help">')[1].split("</div>")[0], /fixture-id|href="\/bff\/login"/);

import { EditorHeading } from "../Features/Applications/Editor/EditorHeading";

for (const action of ["enable", "disable"] as const) {
  const result = renderToStaticMarkup(<EditorHeading title="Application updated" heading={null} statusAction={action} />);
  assert.match(result, /aria-describedby="editor-confirmation"/);
  assert.match(result, action === "enable" ? /Application re-enabled/ : /Application disabled. Existing grants are not revoked/);
  assert.doesNotMatch(result, /secret|clientId|credential/i);
}
const retiredHeading = renderToStaticMarkup(<EditorHeading title="Application permanently retired" heading={null} statusAction="retire" />);
assert.match(retiredHeading, /aria-describedby="editor-confirmation"/);
assert.match(retiredHeading, /Grant revocation was accepted/);
assert.doesNotMatch(retiredHeading, /completed|secret|credential|clientId/i);
const readHeading = renderToStaticMarkup(<EditorHeading title="Application details" heading={null} />);
assert.doesNotMatch(readHeading, /editor-confirmation|Application created/);
const registeredHeading = renderToStaticMarkup(<EditorHeading title="Application details" heading={null} registered />);
assert.match(registeredHeading, /role="status".*aria-describedby="editor-confirmation">Application details/);
assert.match(registeredHeading, /id="editor-confirmation"[^>]*>Application created\./);
assert.doesNotMatch(registeredHeading, /secret|credential/i);

const disclosing = renderToStaticMarkup(<EditorHeading title="Application created" heading={null} disclosing />);
assert.match(disclosing, /aria-describedby="secret-warning"/);
assert.doesNotMatch(disclosing, /created-client-secret|textarea/);
assert.doesNotMatch(readHeading, /secret-warning/);

import { RegistrationFields } from "../Features/Applications/Editor/CreateForm";
import { profiles } from "../Features/Applications/Editor/english";

const webFields = ["redirectUris", "postLogoutRedirectUri", "credentialExpiresAt"];
const keyFields = ["kid", "modulus", "exponent", "credentialExpiresAt"];
const requirements = {
  web: webFields, "par-web": webFields, "keyed-web": ["redirectUris", ...keyFields],
  machine: ["credentialExpiresAt"], "keyed-machine": keyFields, browser: ["redirectUris", "origins"],
  native: ["redirectUris"], device: []
};
assert.deepEqual(Object.keys(profiles).sort(), Object.keys(requirements).sort());
for (const profile of Object.keys(requirements) as (keyof typeof requirements)[]) {
  const html = renderToStaticMarkup(<RegistrationFields profile={profile} notice="" draft={emptyDraft}
    setDraft={() => {}} summary={{ current: null }} errors={{}} />);
  const controls = [...html.matchAll(/<(?:input|textarea) [^>]*id="editor-(\w+)"[^>]*>/g)];
  assert.deepEqual(controls.map(m => m[1]), ["clientId", "displayName", ...requirements[profile]], profile);
  assert.ok(html.includes(profiles[profile].help) && profiles[profile].help.trim().length > 0);
  for (const [control, name] of controls) {
    assert.ok(html.includes('for="editor-' + name + '"'));
    assert.ok(html.includes('id="editor-' + name + '-help">'));
    assert.ok(control.includes('aria-describedby="editor-' + name + '-help"'));
    assert.equal(control.includes('required=""'), name !== "postLogoutRedirectUri");
  }
  assert.equal(html.includes("generated secret is shown once"), ["web", "par-web", "machine"].includes(profile));
}

import { resultMessage, pageSummary } from "../Features/Applications/listText";
const emptyApplications = { kind: "ready" as const, items: [], page: 1, pageSize: 25, hasNextPage: false, expires: 1 };
assert.equal(resultMessage(emptyApplications, false, false).title, "No registered applications");
assert.equal(resultMessage(emptyApplications, false, true).title, "No retired applications");
assert.equal(resultMessage(emptyApplications, true, false).title, "No matching applications");
assert.match(resultMessage({ ...emptyApplications, page: 2 }, true, false).description, /Previous/);
assert.equal(pageSummary(2, 1), "Page 2 · 1 application");
assert.equal(pageSummary(1, 25), "Page 1 · 25 applications");

for (const [outcome, statement] of [
  ["created", "The application was created, but its one-time secret has been removed"],
  ["replaced", "The secret was replaced, but its one-time secret has been removed"],
  ["device-created", "The device application was created."],
  ["native-created", "The native application was created."],
  ["browser-created", "The browser application was created."]
] as const) {
  const markup = renderToStaticMarkup(<ProblemView state={{ kind: "problem", reason: "display-expired", outcome }} />);
  assert.ok(markup.includes(statement));
  assert.doesNotMatch(markup, /may have been created|<textarea/);
}

for (const pathname of ["/grants", "/audit", "/configuration-health", "/key-inventory", "/scopes", "/audiences", "/users", "/roles"]) {
  for (const kind of ["anonymous", "loading", "elapsed", "unavailable"] as const) {
    Object.assign(globalThis, { window: { location: { pathname } }, document: {} });
    const html = renderToStaticMarkup(<Workspace state={{ kind }} check={() => {}} documentation={false} />);
    const main = html.split('<main')[1].split('</main>')[0];
    assert.match(main, /aria-labelledby="session-state"/);
    assert.match(main, /role="status" aria-live="polite" aria-atomic="true"><h2 id="session-state">[^<]+<\/h2><p>[^<]+<\/p>/);
    assert.ok(main.includes('aria-busy="' + (kind === "loading") + '"'));
    assert.equal(main.includes('href="/bff/login"'), kind === "anonymous" || kind === "elapsed");
    assert.equal(main.includes("<button"), kind === "unavailable");
    assert.doesNotMatch(main, /account-id|<table|<time|<input/);
  }
}
