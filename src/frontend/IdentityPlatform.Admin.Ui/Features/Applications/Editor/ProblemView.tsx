import type { Ref } from "react";
import { cloning as cloneText, editing, editorFeedback, editorOutcome, recovery, replacement, retirement, statusChange } from "./english";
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
  const message = state.reason === "expired" ? editorFeedback.expired
    : state.reason === "display-expired" ? retiring ? retirement.expired : publicClient || key ? editorFeedback.displayExpired : editorFeedback.secretExpired
    : state.reason === "forbidden" ? key ? (state.target?.key ? editorFeedback.replaceKeyDenied : editorFeedback.registerKeyDenied) : state.target?.action === "replace" ? editorFeedback.replaceDenied : retiring ? retirement.denied : cloning ? editorFeedback.cloneDenied : lifecycle ? statusChange.denied : editorFeedback.denied
    : state.reason === "missing" ? editorFeedback.missing
    : state.reason === "stale" ? editing.stale
    : state.reason === "conflict" ? editing.conflict
    : state.reason === "invalid" ? editorFeedback.invalid
    : state.reason === "cleared" ? editorFeedback.cleared
    : editorFeedback.unknown;
  return <>
    <div role="status" aria-live="polite" aria-atomic="true">
      <h2 id="editor-heading" tabIndex={-1} ref={heading} aria-describedby="editor-problem-help">{recovery.title}</h2>
    </div>
    <div className="editor-notice">
      <div id="editor-problem-help">
        <p>{message}</p>
        {retiring && (state.reason === "stale" || state.reason === "conflict") && <p>{retirement.review}</p>}
        {!retiring && (state.reason === "stale" || state.reason === "conflict" && state.target?.action === "edit") && <p>{editing.compare}</p>}
        {(state.outcome === "key-unknown" || state.outcome === "unknown" || state.outcome === "native-unknown" || state.outcome === "browser-unknown" || state.outcome === "device-unknown") && <p><strong>{state.target?.action === "edit" ? editing.uncertain : state.target?.key ? replacement.keyUnknown : state.target?.action === "replace" ? replacement.secretUnknown : cloning ? cloneText.uncertain : retiring ? retirement.uncertain : lifecycle ? statusChange.uncertain : editorFeedback.possibleCreation}</strong> {cloning ? recovery.clone : state.target?.action === "replace" ? replacement.verify : retiring ? retirement.verify : lifecycle ? statusChange.verify : state.target ? editorFeedback.checkDetails : editorFeedback.checkList} {!key && !publicClient && !retiring && !lifecycle && state.target?.action !== "edit" && editorFeedback.unavailableSecret}</p>}
        {(state.outcome === "created" || state.outcome === "replaced") && <p>{state.outcome === "created" ? editorFeedback.created : editorFeedback.replaced}</p>}
        {state.outcome === "key-created" && <p>{recovery.keyCreated}</p>}
        {state.outcome === "device-created" && <p>{editorOutcome.device}</p>}
        {state.outcome === "browser-created" && <p>{editorOutcome.browser}</p>}
        {state.outcome === "native-created" && <p>{editorOutcome.native}</p>}
        {state.outcome === "updated" && retiring && <p>{retirement.saved} {retirement.accepted}</p>}
        {state.outcome === "updated" && !retiring && <p>{state.target?.action === "enable" ? statusChange.enabled : state.target?.action === "disable" ? statusChange.disabled : state.target?.key ? replacement.keySaved : editing.saved}</p>}
        {state.outcome === "cloned" && <p>{cloneText.cleared}</p>}
        {state.outcome === "not-sent" && cloning && <p>{cloneText.unsent}</p>}
        {state.outcome === "not-sent" && lifecycle && <p>{statusChange.unsent}</p>}
        {state.outcome === "not-sent" && retiring && <p>{retirement.unsent}</p>}
        {retiring && state.outcome !== "not-sent" && <p>{retirement.recover} <a href="/retired-applications">{retirement.navigation}</a>.</p>}
        {state.outcome === "not-sent" && !lifecycle && !cloning && !retiring && <p>{state.target?.action === "edit" ? editorFeedback.editUnsent : state.target?.key ? editorFeedback.keyUnsent : state.target?.action === "replace" ? editorFeedback.secretUnsent : editorFeedback.createUnsent}</p>}
      </div>
      {cloning && state.outcome === "unknown" && state.target?.clientId && <p>{recovery.client} <bdi>{state.target.clientId}</bdi></p>}
      {state.target && !(cloning && state.outcome === "unknown") && state.reason !== "expired" && <div className="actions"><Button onClick={reload}>{editing.reload}</Button></div>}
      {(state.reason === "expired" || state.reason === "forbidden" && sensitive) && <div className="actions"><Button asChild><a href="/bff/login">{editorOutcome.signIn}</a></Button></div>}
    </div>
  </>;
}
