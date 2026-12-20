import { useEffect, useRef, useState, type KeyboardEvent } from "react";

/** A late narrow-layout event must preserve a menu that the user has already opened. */
export function menuAfterResize(narrow: boolean, linkFocused: boolean, open: boolean) {
  return narrow && (linkFocused || open);
}

/** Keep the current keyboard target visible when moving between a disclosure and the desktop sidebar. */
export function useNavigation() {
  const [menu, setMenu] = useState(false);
  const toggle = useRef<HTMLButtonElement>(null);
  const links = useRef<HTMLElement>(null);
  useEffect(() => {
    const narrow = window.matchMedia("(max-width: 640px)");
    function resize(event: MediaQueryListEvent) {
      const mobile = narrow.matches;
      if (event.matches !== mobile) return;
      const linkFocused = links.current?.contains(document.activeElement) === true;
      if (!mobile && document.activeElement === toggle.current) links.current?.querySelector("a")?.focus();
      setMenu(open => menuAfterResize(mobile, linkFocused, open));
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
