import { useRef } from "react";
import { introductions, overview, pages, shell } from "./english";
import { KeyInventory } from "../KeyInventory/KeyInventory";
import { Dashboard } from "../ConfigurationHealth/Dashboard";
import { AuditWorkspace } from "../Audit/AuditWorkspace";
import { AccessWorkspace } from "../Access/AccessWorkspace";
import { RolesWorkspace } from "../Roles/RolesWorkspace";
import { UsersWorkspace } from "../Users/UsersPanel";
import { CatalogueWorkspace } from "../Catalogue/CatalogueWorkspace";
import { ApplicationsWorkspace } from "../Applications/Editor/ApplicationsWorkspace";
import { useNavigation } from "./useNavigation";
import { Icon } from "../../Components/Icon";
import { ThemeControl } from "./ThemeControl";
import { SessionPanel } from "../Session/SessionPanel";
import { useSession } from "../Session/useSession";

const navigation: { path: keyof typeof pages; icon: "grid" | "shield" | "clock" | "key"; authenticated?: boolean }[] = [
  { path: "/", icon: "grid" }, { path: "/retired-applications", icon: "grid" },
  { path: "/applications", icon: "grid" }, { path: "/scopes", icon: "grid" },
  { path: "/audiences", icon: "grid" }, { path: "/users", icon: "grid" },
  { path: "/roles", icon: "shield" }, { path: "/grants", icon: "shield" },
  { path: "/configuration-health", icon: "shield", authenticated: true },
  { path: "/key-inventory", icon: "key", authenticated: true },
  { path: "/audit", icon: "clock", authenticated: true }, { path: "/session", icon: "shield" }
];

/** Presents real session and application journeys through the protected BFF. */
export function App({ documentation }: { documentation: boolean }) {
  const session = useSession();
  return <Workspace documentation={documentation} {...session} />;
}

/** Derive presentation only from the current observation, independently of session acquisition. */
export function Workspace({ documentation, state, check }: ReturnType<typeof useSession> & { documentation: boolean }) {
  const path = window.location.pathname;
  const route = Object.hasOwn(pages, path) ? path as keyof typeof pages : "/";
  const retired = route === "/retired-applications";
  const applications = retired || route === "/applications";
  const catalogue = route === "/scopes" ? "scope" : route === "/audiences" ? "audience" : undefined;
  const audit = route === "/audit";
  const dashboard = route === "/configuration-health";
  const inventory = route === "/key-inventory";
  const access = route === "/grants";
  const roles = route === "/roles";
  const users = route === "/users";
  const detail = route === "/session";
  const { menu, toggle, links, dismiss, change } = useNavigation();
  const page = pages[route];
  const title = useRef<HTMLHeadingElement>(null);
  // A retry removes its button. Keep focus on the persistent route heading even if access returns.
  function retrySession() {
    title.current?.focus();
    check();
  }
  const intro = route !== "/" ? introductions[route] : state.kind === "authenticated" ? overview.signedIn :
    state.kind === "anonymous" ? overview.anonymous : undefined;
  document.title = shell.title(page);
  return <div className="workspace">
    <a className="skip-link" href="#main">{shell.skip}</a>
    <aside className="sidebar" onKeyDown={dismiss}>
      <a className="brand" href="/" aria-label={shell.home}><span className="brand-mark"><Icon name="shield" /></span><span>{shell.brand}<span className="brand-admin">{shell.brandSuffix}</span></span></a>
      <button ref={toggle} type="button" className="menu-toggle" aria-expanded={menu} aria-controls="workspace-navigation" onClick={change}><Icon name="menu" /><span>{shell.menu}</span></button>
      <nav ref={links} id="workspace-navigation" aria-label={shell.workspace} className={menu ? "navigation navigation-open" : "navigation"}>
        <p className="nav-label">{shell.workspace}</p>
        {navigation.map(({ path, icon, authenticated }) => !authenticated || state.kind === "authenticated" ?
          <a key={path} href={path} aria-current={path === route ? "page" : undefined}><Icon name={icon} />{pages[path]}</a> : null)}
        {documentation && state.kind === "authenticated" && <>
          <p className="nav-label">{shell.documentation}</p>
          <a href="/docs/scalar/"><Icon name="book" />{shell.scalar}</a>
          <a href="/docs/swagger/index.html"><Icon name="book" />{shell.swagger}</a>
        </>}
      </nav>
      <div className="sidebar-footer"><span className="environment-dot" /><span>{shell.environment}</span></div>
    </aside>
    <div className="workspace-body">
      <header className="topbar"><div className="breadcrumb"><span>{shell.workspace}</span><span aria-hidden="true">/</span><strong>{page}</strong></div><ThemeControl /></header>
      <main id="main" tabIndex={-1}>
        <div className="page-heading"><p className="eyebrow">{overview.eyebrow}</p>
          <h1 tabIndex={-1} ref={title}>{route === "/" ? overview.welcome : page}</h1>{intro && <p>{intro}</p>}</div>
        {inventory ? <KeyInventory session={state} check={retrySession} /> : dashboard ? <Dashboard session={state} check={retrySession} /> : audit ? <AuditWorkspace session={state} check={retrySession} /> : access ? <AccessWorkspace session={state} check={retrySession} /> : roles ? <RolesWorkspace session={state} check={retrySession} /> : users ? <UsersWorkspace session={state} check={retrySession} /> : catalogue ? <CatalogueWorkspace kind={catalogue} session={state} check={retrySession} /> : applications ? <ApplicationsWorkspace session={state} retired={retired} /> : <SessionPanel state={state} check={check} detail={detail} />}
        {route === "/" && <div className="overview-grid">
          <section className="info-card"><span className="card-icon"><Icon name="shield" /></span>
            <h2>{overview.methods}</h2><p>{overview.options}</p>
            <a className="text-link" href="/session">{overview.review} <Icon name="arrow" /></a></section>
          <section className="info-card"><span className="card-icon"><Icon name="clock" /></span>
            <h2>{overview.status}</h2><p>{overview.timing}</p><p className="card-footnote">{overview.reminder}</p></section>
        </div>}
        {detail && <section className="quiet-note"><Icon name="clock" />
          <div><h2>{overview.detail}</h2><p>{overview.explanation}</p></div></section>}
        <footer className="page-footer"><a href="/admin-assets/notices.txt">{shell.notices}</a><span>{shell.retention}</span></footer>
      </main>
    </div>
  </div>;
}
