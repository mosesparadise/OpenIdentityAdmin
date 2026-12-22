import type { Ref } from "react";
import { cloning as cloneText, editing, recovery, replacement, retirement, statusChange } from "./english";
import { Button } from "../../../Components/Button";
import type { EditorState } from "./controller";
/** Describes uncertainty without claiming rollback or presenting an automatic mutation retry. */
export function ProblemView({ state, reload, heading }: { heading?: Ref<HTMLHeadingElement>; state: Extract<EditorState, { kind: "problem" }>; reload?: () => void }) {
  const key = state.target?.key || state.outcome === "key-unknown" || state.outcome === "key-created";
  const publicClient = state.outcome === "device-created" || state.outcome === "device-unknown" || state.outcome === "browser-created" || state.outcome === "browser-unknown" || state.outcome === "native-created" || state.outcome === "native-unknown";
  const lifecycle = state.target?.action === "disable" || state.target?.action === "enable";
  const retiring = state.target?.action === "retire";
  const cloning = state.target?.action === "clone";
  const sensitive = retiring || cloning || lifecycle || state.target?.action === "replace";
  const message = state.reason === "expired" ? "Your session observation has ended. Sign in again to continue."
    : state.reason === "display-expired" ? retiring ? retirement.expired : publicClient || key ? "This display has expired. Return to applications to read current details." : "This display has expired. Return to applications to read current details; a secret’s expiry does not end your session."
    : state.reason === "forbidden" ? key ? (state.target?.key ? "Replacing a public key requires credential permission and recent MFA." : "Registering a key requires application-write and credential permissions and recent MFA.") : state.target?.action === "replace" ? "Secret replacement requires current credential permission and a recent MFA sign-in. Sign in again to refresh your authentication; contact your administrator if access remains restricted." : retiring ? retirement.denied : cloning ? "Cloning requires current application-write permission and a recent MFA sign-in. Sign in again or contact your administrator." : lifecycle ? statusChange.denied : "Your current permissions do not allow this operation."
    : state.reason === "missing" ? "This registration could not be found."
    : state.reason === "stale" ? editing.stale
    : state.reason === "conflict" ? editing.conflict
    : state.reason === "invalid" ? "The server could not accept this request."
    : state.reason === "cleared" ? "The editor was cleared when you left or hid this view."
    : "We couldn’t confirm the requested operation.";
  return <>
    <div role="status" aria-live="polite" aria-atomic="true">
      <h2 id="editor-heading" tabIndex={-1} ref={heading} aria-describedby="editor-problem-help">{recovery.title}</h2>
    </div>
    <div className="editor-notice">
      <div id="editor-problem-help">
        <p>{message}</p>
        {retiring && (state.reason === "stale" || state.reason === "conflict") && <p>{retirement.review}</p>}
        {!retiring && (state.reason === "stale" || state.reason === "conflict" && state.target?.action === "edit") && <p>{editing.compare}</p>}
        {(state.outcome === "key-unknown" || state.outcome === "unknown" || state.outcome === "native-unknown" || state.outcome === "browser-unknown" || state.outcome === "device-unknown") && <p><strong>{state.target?.action === "edit" ? editing.uncertain : state.target?.key ? replacement.keyUnknown : state.target?.action === "replace" ? replacement.secretUnknown : cloning ? cloneText.uncertain : retiring ? retirement.uncertain : lifecycle ? statusChange.uncertain : "The application may have been created."}</strong> {cloning ? recovery.clone : state.target?.action === "replace" ? replacement.verify : retiring ? retirement.verify : lifecycle ? statusChange.verify : state.target ? "Reload current details before explicitly making another change." : "Check the applications list and details before attempting another create."} {!key && !publicClient && !retiring && !lifecycle && state.target?.action !== "edit" && "An undisplayed secret cannot be recovered. You can explicitly replace it from current details."}</p>}
        {(state.outcome === "created" || state.outcome === "replaced") && <p>The {state.outcome === "created" ? "application was created"  : "secret was replaced"}, but its one-time secret has been removed from this view. Details cannot retrieve it; you can explicitly replace it from current details.</p>}
        {state.outcome === "key-created" && <p>{recovery.keyCreated}</p>}
        {state.outcome === "device-created" && <p>The device application was created. Reload its details for integration settings.</p>}
        {state.outcome === "browser-created" && <p>The browser application was created. Reload details to read its callbacks and allowed origins.</p>}
        {state.outcome === "native-created" && <p>The native application was created. Reload details to read its registered callbacks.</p>}
        {state.outcome === "updated" && retiring && <p>{retirement.saved} {retirement.accepted}</p>}
        {state.outcome === "updated" && !retiring && <p>{state.target?.action === "enable" ? statusChange.enabled : state.target?.action === "disable" ? statusChange.disabled : state.target?.key ? replacement.keySaved : editing.saved}</p>}
        {state.outcome === "cloned" && <p>{cloneText.cleared}</p>}
        {state.outcome === "not-sent" && cloning && <p>{cloneText.unsent}</p>}
        {state.outcome === "not-sent" && lifecycle && <p>{statusChange.unsent}</p>}
        {state.outcome === "not-sent" && retiring && <p>{retirement.unsent}</p>}
        {retiring && state.outcome !== "not-sent" && <p>{retirement.recover} <a href="/retired-applications">{retirement.navigation}</a>.</p>}
        {state.outcome === "not-sent" && !lifecycle && !cloning && !retiring && <p>No {state.target?.action === "edit" ? "edit" : state.target?.key ? "key replacement" : state.target?.action === "replace" ? "secret replacement" : "creation"} request was sent by this operation.</p>}
      </div>
      {cloning && state.outcome === "unknown" && state.target?.clientId && <p>{recovery.client} <bdi>{state.target.clientId}</bdi></p>}
      {state.target && !(cloning && state.outcome === "unknown") && state.reason !== "expired" && <div className="actions"><Button onClick={reload}>{editing.reload}</Button></div>}
      {(state.reason === "expired" || state.reason === "forbidden" && sensitive) && <div className="actions"><Button asChild><a href="/bff/login">Sign in</a></Button></div>}
    </div>
  </>;
}
