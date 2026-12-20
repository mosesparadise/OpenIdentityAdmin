import { target, clearTarget } from "../../ConfigurationHealth/investigation";
import { ConsentPanel } from "./Consent/ConsentPanel";
import { isKeyedProfile, keyedWebProfile } from "./input";
import { useEffect, useLayoutEffect, useRef } from "react";
import { Button } from "../../../Components/Button";
import type { SessionState } from "../../Session/observation";
import { ApplicationsPanel } from "../ApplicationsPanel";
import { focusList } from "./focus";
import { useEditor } from "./useEditor";
import { LifecycleForm } from "./LifecycleForm";
import { UpdateForm } from "./UpdateForm";
import { CloneForm } from "./CloneForm";
import { CreateForm } from "./CreateForm";
import { DetailsView } from "./DetailsView";
import { ProblemView } from "./ProblemView";
import { ScopePanel } from "./Scopes/ScopePanel";
import { GrantPanel } from "./Grants/GrantPanel";

/** Keeps create/details navigation in ephemeral memory on the existing native Aspire Applications route. */
export function ApplicationsWorkspace({ session, retired = false }: { session: SessionState; retired?: boolean }) {
  const { state, owner } = useEditor(session);
  useEffect(() => {
    const id = target(window.location.hash);
    if (session.kind === "authenticated" && owner.current && id) {
      clearTarget();
      void owner.current.details(id);
    }
  }, [session.kind, owner]);
  const heading = useRef<HTMLHeadingElement>(null);
  const createButton = useRef<HTMLButtonElement>(null);
  const listHeading = useRef<HTMLHeadingElement>(null);
  const previous = useRef(state.kind);
  const cloneButton = useRef<HTMLButtonElement>(null);
  const retireButton = useRef<HTMLButtonElement>(null);
  const lifecycleButton = useRef<HTMLButtonElement>(null);
  useLayoutEffect(() => {
    if (state.kind === "details" && previous.current === "retire-form") retireButton.current?.focus();
    else if (state.kind === "details" && (previous.current === "disable-form" || previous.current === "enable-form")) lifecycleButton.current?.focus();
    else if (state.kind === "details" && previous.current === "clone-form") cloneButton.current?.focus();
    else if (state.kind !== "list") heading.current?.focus();
    else if (previous.current !== "list") focusList(createButton.current, listHeading.current);
    previous.current = state.kind;
  }, [state]);
  const back = () => state.kind === "working" ? owner.current?.suspend() : owner.current?.list();
  if (state.kind === "list") return <>
    <h2 tabIndex={-1} ref={listHeading}>Application actions</h2>
    {!retired && <div className="application-create-bar"><Button ref={createButton} disabled={session.kind !== "authenticated"} onClick={() => owner.current?.newForm()}>Create application</Button>
      <p>{session.kind === "authenticated" ? "Your current permissions are checked when you submit." : "Sign in to create an application."}</p></div>}
    <ApplicationsPanel retired={retired} onDetails={id => { void owner.current?.details(id); }} />
  </>;
  const title = state.kind === "form" ? "Create application" : state.kind === "created" ? "Application created" : state.kind === "cloned" ? "Application cloned" : state.kind === "clone-form" ? "Clone application"
     : state.kind === "edit-form" ? "Edit application" : state.kind === "replacement-form" ? (isKeyedProfile(state.details.profile) ? "Replace public key" : "Replace secret") : state.kind === "updated" ? "Application updated" : state.kind === "replaced" ? "Secret replaced"
     : state.kind === "retire-form" ? "Permanently retire application" : state.kind === "disable-form" ? "Disable application" : state.kind === "enable-form" ? "Re-enable application"
    : state.kind === "details" ? "Application details" : state.kind === "working" ? state.operation === "retire" ? "Retiring application…" : state.operation === "clone" ? "Cloning application…" : (state.operation === "create" || state.operation === "create-device" || state.operation === "create-key" || state.operation === "create-native" || state.operation === "create-browser") ? "Creating application…" : state.operation === "edit" ? "Saving changes…" : state.operation === "replace-key" ? "Replacing public key…" : state.operation === "replace" ? "Replacing secret…" : state.operation === "disable" ? "Disabling application…" : state.operation === "enable" ? "Re-enabling application…" : "Loading application details…" : "Review application status";
  return <section className="applications-card application-editor" aria-labelledby="editor-heading" aria-busy={state.kind === "working"}>
    <div role="status" aria-live="polite" aria-atomic="true"><h2 id="editor-heading" tabIndex={-1} ref={heading}>{title}</h2></div>
    {state.kind === "form" && <>
      <CreateForm submit={(draft, native) => owner.current?.create(draft, native) ?? Promise.resolve({})} cancel={back} /></>}
    {state.kind === "clone-form" && <CloneForm base={state} submit={draft => owner.current?.clone(draft) ?? Promise.resolve({})} cancel={() => owner.current?.cancelForm()} />}
    {state.kind === "cloned" && <p className="editor-help">The clone is disabled. Save its new secret, then explicitly enable the application when ready. No credentials, user grants or consent were copied.</p>}
    {(state.kind === "edit-form" || state.kind === "replacement-form") && <UpdateForm details={state.details} action={state.kind === "edit-form" ? "edit" : "replace"}
      edit={draft => owner.current?.edit(draft) ?? Promise.resolve({})} replace={draft => owner.current?.replace(draft) ?? Promise.resolve({})} cancel={() => owner.current?.cancelForm()} />}
    {(state.kind === "disable-form" || state.kind === "enable-form") && <LifecycleForm details={state.details} enabled={state.kind === "enable-form"}
      submit={input => owner.current?.lifecycle(input) ?? Promise.resolve({})} cancel={() => owner.current?.cancelForm()} />}
    {state.kind === "retire-form" && <LifecycleForm details={state.details} enabled={false} retire submit={input => owner.current?.retire(input) ?? Promise.resolve({})} cancel={() => owner.current?.cancelForm()} />}
    {state.kind === "working" && <p className="editor-help">{state.operation === "create-key" ? "Registering the application’s public key. If the response is interrupted, look up the client ID in Applications." : state.operation === "create-device" ? "Registering the device application. If the response is lost, check the applications list for its client ID." : state.operation === "create-browser" ? "Registering the browser application. If the response is lost, check the applications list for its client ID." : state.operation === "create-native" ? "Registering the public native application. If the response is lost, check the applications list for its client ID." : state.operation === "create" ? "Keep this page visible. Creation is sent once; an interrupted response may leave a created application without its one-time secret." : state.operation !== "read" ? "Keep this page visible. This change is sent once. An interrupted response may leave an unknown outcome; it will not be retried automatically." : "Checking current access and reading sanitized metadata."}</p>}
    {(state.kind === "details" || state.kind === "created" || state.kind === "updated" || state.kind === "replaced" || state.kind === "cloned") && <DetailsView retireRef={retireButton} retire={() => owner.current?.open("retire")} details={state.details} secret={state.kind === "created" || state.kind === "replaced" || state.kind === "cloned" ? state.secret : undefined} dismiss={() => owner.current?.dismiss()} edit={() => owner.current?.open("edit")} replace={() => owner.current?.open("replace")} cloneRef={cloneButton} clone={() => { void owner.current?.openClone(); }} lifecycleRef={lifecycleButton} lifecycle={() => owner.current?.open(state.details.enabled ? "disable" : "enable")} />}
    {(state.kind === "details" || state.kind === "updated") && state.details.editable && <ScopePanel key={`scopes:${state.details.id}:${state.etag}:${state.expires}`} base={state} reload={() => { void owner.current?.details(state.details.id); }} />}
    {(state.kind === "details" || state.kind === "updated") && state.details.editable && (state.details.profile === "managed-web-v1" || state.details.profile === keyedWebProfile) && <ConsentPanel key={`consent:${state.details.id}:${state.etag}:${state.expires}`} base={state} reload={() => { void owner.current?.details(state.details.id); }} />}
    {(state.kind === "details" || state.kind === "updated") && (state.details.editable || state.details.retired) && <GrantPanel key={`${state.details.id}:${state.etag}:${state.expires}`} base={state} />}
    {state.kind === "problem" && <ProblemView state={state} reload={() => { if (state.target) void owner.current?.details(state.target.id); }} />}
    {state.kind !== "form" && state.kind !== "edit-form" && state.kind !== "replacement-form" && state.kind !== "disable-form" && state.kind !== "enable-form" && state.kind !== "clone-form" && state.kind !== "retire-form" && <div className="actions"><Button secondary onClick={back}>{state.kind === "working" ? "Stop waiting" : "Back to applications"}</Button></div>}
  </section>;
}
