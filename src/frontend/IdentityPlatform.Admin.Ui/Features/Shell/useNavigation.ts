import { useEffect, useRef, useState, type KeyboardEvent } from "react";

/** Keep the current keyboard target visible when moving between a disclosure and the desktop sidebar. */
export function useNavigation() {
  const [menu, setMenu] = useState(false);
  const toggle = useRef<HTMLButtonElement>(null);
  const links = useRef<HTMLElement>(null);
  useEffect(() => {
    const narrow = window.matchMedia("(max-width: 640px)");
    function resize() {
      if (narrow.matches) {
        setMenu(links.current?.contains(document.activeElement) === true);
      } else {
        if (document.activeElement === toggle.current) links.current?.querySelector("a")?.focus();
        setMenu(false);
      }
    }
    narrow.addEventListener("change", resize);
    return () => narrow.removeEventListener("change", resize);
  }, []);

  function dismiss(event: KeyboardEvent<HTMLElement>) {
    if (menu && event.key === "Escape") {
      event.preventDefault();
      toggle.current?.focus();
      setMenu(false);
    }
  }
  return { menu, toggle, links, dismiss, change: () => setMenu(open => !open) };
}
