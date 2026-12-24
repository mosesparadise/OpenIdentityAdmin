import { EditorHeading } from "./EditorHeading";
import { WorkingView } from "./WorkingView";
import { detail } from "./detailsText";
import { cloning, confirmation, editing, entry, replacement, retirement } from "./english";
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
  const replaceButton = useRef<HTMLButtonElement>(null);
  const editButton = useRef<HTMLButtonElement>(null);
  const cloneButton = useRef<HTMLButtonElement>(null);
  const retireButton = useRef<HTMLButtonElement>(null);
  const lifecycleButton = useRef<HTMLButtonElement>(null);
  useLayoutEffect(() => {
    if (state.kind === "details" && previous.current === "edit-form") editButton.current?.focus();
    else if (state.kind === "details" && previous.current === "replacement-form") replaceButton.current?.focus();
    else if (state.kind === "details" && previous.current === "retire-form") retireButton.current?.focus();
    else if (state.kind === "details" && (previous.current === "disable-form" || previous.current === "enable-form")) lifecycleButton.current?.focus();
    else if (state.kind === "details" && previous.current === "clone-form") cloneButton.current?.focus();
    else if (state.kind !== "list") heading.current?.focus();
    else if (previous.current !== "list") focusList(createButton.current, listHeading.current);
    previous.current = state.kind;
  }, [state]);
  const back = () => state.kind === "working" ? owner.current?.suspend() : owner.current?.list();
  if (state.kind === "list") return <>
    <h2 tabIndex={-1} ref={listHeading}>{entry.actions}</h2>
    {!retired && <div className="application-create-bar"><Button ref={createButton} aria-describedby="create-help" disabled={session.kind !== "authenticated"} onClick={() => owner.current?.newForm()}>{entry.create}</Button>
      <p id="create-help">{entry.help[session.kind]}</p></div>}
    <ApplicationsPanel retired={retired} onDetails={id => { void owner.current?.details(id); }} />
  </>;
  if (state.kind === "working") return <section className="applications-card application-editor" aria-labelledby="editor-heading">
    <WorkingView operation={state.operation} heading={heading} stop={back} />
  </section>;
  const disclosing = state.kind === "created" || state.kind === "replaced" || state.kind === "cloned";
  const title = state.kind === "form" ? entry.create : state.kind === "created" ? confirmation.created : state.kind === "cloned" ? cloning.success : state.kind === "clone-form" ? detail.clone
     : state.kind === "edit-form" ? detail.edit : state.kind === "replacement-form" ? (isKeyedProfile(state.details.profile) ? detail.replaceKey : detail.replaceSecret)
     : state.kind === "updated" ? (state.details.retired ? retirement.heading : state.keyReplaced ? replacement.key : editing.updated) : state.kind === "replaced" ? replacement.secret
     : state.kind === "retire-form" ? retirement.action : state.kind === "disable-form" ? detail.disable : state.kind === "enable-form" ? detail.enable
    : confirmation.details;
  return <section className="applications-card application-editor" aria-labelledby="editor-heading">
    {state.kind === "problem" ? <ProblemView heading={heading} state={state} reload={() => { if (state.target) void owner.current?.details(state.target.id); }} /> :
      <EditorHeading title={title} disclosing={disclosing} heading={heading} statusAction={state.kind === "updated" ? (state.details.retired ? "retire" : state.statusAction) : undefined} registered={state.kind === "details" && state.registered} />}
    {state.kind === "form" && <>
      <CreateForm submit={(draft, native) => owner.current?.create(draft, native) ?? Promise.resolve({})} cancel={back} /></>}
    {state.kind === "clone-form" && <CloneForm base={state} submit={draft => owner.current?.clone(draft) ?? Promise.resolve({})} cancel={() => owner.current?.cancelForm()} />}
    {state.kind === "cloned" && <p className="editor-help">{cloning.next}</p>}
    {(state.kind === "edit-form" || state.kind === "replacement-form") && <UpdateForm details={state.details} action={state.kind === "edit-form" ? "edit" : "replace"}
      edit={draft => owner.current?.edit(draft) ?? Promise.resolve({})} replace={draft => owner.current?.replace(draft) ?? Promise.resolve({})} cancel={() => owner.current?.cancelForm()} />}
    {(state.kind === "disable-form" || state.kind === "enable-form") && <LifecycleForm details={state.details} enabled={state.kind === "enable-form"}
      submit={input => owner.current?.lifecycle(input) ?? Promise.resolve({})} cancel={() => owner.current?.cancelForm()} />}
    {state.kind === "retire-form" && <LifecycleForm details={state.details} enabled={false} retire submit={input => owner.current?.retire(input) ?? Promise.resolve({})} cancel={() => owner.current?.cancelForm()} />}
    {(state.kind === "details" || state.kind === "created" || state.kind === "updated" || state.kind === "replaced" || state.kind === "cloned") && <DetailsView replaceRef={replaceButton} editRef={editButton} retireRef={retireButton} retire={() => owner.current?.open("retire")} details={state.details} secret={disclosing ? state.secret : undefined} dismiss={() => owner.current?.dismiss()} edit={() => owner.current?.open("edit")} replace={() => owner.current?.open("replace")} cloneRef={cloneButton} clone={() => { void owner.current?.openClone(); }} lifecycleRef={lifecycleButton} lifecycle={() => owner.current?.open(state.details.enabled ? "disable" : "enable")} />}
    {(state.kind === "details" || state.kind === "updated") && state.details.editable && <ScopePanel key={`scopes:${state.details.id}:${state.etag}:${state.expires}`} base={state} reload={() => { void owner.current?.details(state.details.id); }} />}
    {(state.kind === "details" || state.kind === "updated") && state.details.editable && (state.details.profile === "managed-web-v1" || state.details.profile === keyedWebProfile) && <ConsentPanel key={`consent:${state.details.id}:${state.etag}:${state.expires}`} base={state} reload={() => { void owner.current?.details(state.details.id); }} />}
    {(state.kind === "details" || state.kind === "updated") && (state.details.editable || state.details.retired) && <GrantPanel key={`${state.details.id}:${state.etag}:${state.expires}`} base={state} />}
    {state.kind !== "form" && state.kind !== "edit-form" && state.kind !== "replacement-form" && state.kind !== "disable-form" && state.kind !== "enable-form" && state.kind !== "clone-form" && state.kind !== "retire-form" && <div className="actions"><Button secondary onClick={back}>{entry.backToApplications}</Button></div>}
  </section>;
}
