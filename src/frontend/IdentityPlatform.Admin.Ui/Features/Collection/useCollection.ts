import { flushSync } from "react-dom";
import { useEffect, useRef, useState } from "react";
import { CollectionController } from "./controller";
import type { CollectionState, Query, Result } from "./observation";

/** Binds list observations to the mounted page and clears them before browser history snapshots. */
export function useCollection<Item>(load: (query: Query, signal: AbortSignal) => Promise<Result>,
  observe: (result: Result, query: Query, now: number) => CollectionState<Item>) {
  const [state, setState] = useState<CollectionState<Item>>({ kind: "loading" });
  const owner = useRef<CollectionController<Item> | null>(null);
  const query = useRef<Query>({ search: "", page: 1, pageSize: 25 });
  useEffect(() => {
    const controller = new CollectionController(load, observe, setState);
    owner.current = controller;
    const hide = () => { flushSync(() => controller.suspend()); };
    const show = (event: PageTransitionEvent) => { if (event.persisted) void controller.check(query.current); else controller.checkDeadline(); };
    const visible = () => controller.checkDeadline();
    window.addEventListener("pagehide", hide); window.addEventListener("pageshow", show);
    document.addEventListener("visibilitychange", visible);
    void controller.check(query.current);
    return () => {
      controller.dispose(); owner.current = null;
      window.removeEventListener("pagehide", hide); window.removeEventListener("pageshow", show);
      document.removeEventListener("visibilitychange", visible);
    };
  }, [load, observe]);
  return { state, query: query.current, check: (next?: Query) => { if (next) query.current = next; void owner.current?.check(query.current); } };
}
