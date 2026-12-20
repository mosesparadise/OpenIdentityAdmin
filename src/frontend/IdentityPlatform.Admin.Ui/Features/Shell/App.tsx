import { introductions, overview, pages } from "./english";
import { KeyInventory } from "../KeyInventory/KeyInventory";
import { Dashboard } from "../ConfigurationHealth/Dashboard";
import { AuditWorkspace } from "../Audit/AuditWorkspace";
import { AccessWorkspace } from "../Access/AccessWorkspace";
import { RolesWorkspace } from "../Roles/RolesWorkspace";
import { UsersWorkspace } from "../Users/UsersPanel";
import { CatalogueWorkspace } from "../Catalogue/CatalogueWorkspace";
import { ApplicationsWorkspace } from "../Applications/Editor/ApplicationsWorkspace";
import { useState } from "react";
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
  const [menu, setMenu] = useState(false);
  const page = pages[route];
  const intro = route !== "/" ? introductions[route] : state.kind === "authenticated" ? overview.signedIn :
    state.kind === "anonymous" ? overview.anonymous : undefined;
  document.title = `${page} · OpenIdentityAdmin`;
  return <div className="workspace">
    <a className="skip-link" href="#main">Skip to content</a>
    <aside className="sidebar">
      <a className="brand" href="/" aria-label="OpenIdentityAdmin home"><span className="brand-mark"><Icon name="shield" /></span><span>OpenIdentity<span className="brand-admin">Admin</span></span></a>
      <button className="menu-toggle" aria-expanded={menu} aria-controls="workspace-navigation" onClick={() => setMenu(!menu)}><Icon name="menu" /><span>Navigation</span></button>
      <nav id="workspace-navigation" aria-label="Workspace" className={menu ? "navigation navigation-open" : "navigation"}>
        <p className="nav-label">Workspace</p>
        {navigation.map(({ path, icon, authenticated }) => !authenticated || state.kind === "authenticated" ?
          <a key={path} href={path} aria-current={path === route ? "page" : undefined}><Icon name={icon} />{pages[path]}</a> : null)}
        {documentation && state.kind === "authenticated" && <>
          <p className="nav-label">API documentation</p>
          <a href="/docs/scalar/"><Icon name="book" />Scalar</a>
          <a href="/docs/swagger/index.html"><Icon name="book" />Swagger UI</a>
        </>}
      </nav>
      <div className="sidebar-footer"><span className="environment-dot" /><span>Local development</span></div>
    </aside>
    <div className="workspace-body">
      <header className="topbar"><div className="breadcrumb"><span>Workspace</span><span aria-hidden="true">/</span><strong>{page}</strong></div><ThemeControl /></header>
      <main id="main" tabIndex={-1}>
        <div className="page-heading"><p className="eyebrow">{overview.eyebrow}</p>
          <h1>{route === "/" ? overview.welcome : page}</h1>{intro && <p>{intro}</p>}</div>
        {inventory ? <KeyInventory session={state} check={check} /> : dashboard ? <Dashboard session={state} check={check} /> : audit ? <AuditWorkspace session={state} check={check} /> : access ? <AccessWorkspace session={state} check={check} /> : roles ? <RolesWorkspace session={state} check={check} /> : users ? <UsersWorkspace session={state} check={check} /> : catalogue ? <CatalogueWorkspace kind={catalogue} session={state} /> : applications ? <ApplicationsWorkspace session={state} retired={retired} /> : <SessionPanel state={state} check={check} detail={detail} />}
        {route === "/" && <div className="overview-grid">
          <section className="info-card"><span className="card-icon"><Icon name="shield" /></span>
            <h2>{overview.methods}</h2><p>{overview.options}</p>
            <a className="text-link" href="/session">{overview.review} <Icon name="arrow" /></a></section>
          <section className="info-card"><span className="card-icon"><Icon name="clock" /></span>
            <h2>{overview.status}</h2><p>{overview.timing}</p><p className="card-footnote">{overview.reminder}</p></section>
        </div>}
        {detail && <section className="quiet-note"><Icon name="clock" />
          <div><h2>{overview.detail}</h2><p>{overview.explanation}</p></div></section>}
        <footer className="page-footer"><a href="/admin-assets/notices.txt">OpenIdentityAdmin · Notices</a><span>Local development · Data is discarded when the run ends</span></footer>
      </main>
    </div>
  </div>;
}
