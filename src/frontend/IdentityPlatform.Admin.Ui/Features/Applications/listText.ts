import type { ApplicationState } from "./observation";

export const list = {
  prefix: "Client ID starts with",
  hint: "Case-sensitive. Symbols are matched literally.",
  size: "Per page",
  pending: "Select Search to apply your changes. Paging and reload use the last search.",
  search: "Search",
  registered: "Registered applications",
  retired: "Retired applications",
  registeredTable: "Registered applications table",
  retiredTable: "Retired applications table",
  caption: (retired: boolean, page: number) => `${retired ? "Retired" : "Registered"} applications, page ${page}`,
  name: "Name",
  client: "Client ID",
  type: "Type",
  details: "Details",
  unnamed: "Unnamed application",
  unspecified: "Not specified",
  view: "View details",
  viewFor: (client: string) => `View details for ${client}`,
  unavailable: "Details unavailable",
  previous: "Previous",
  next: "Next",
  signIn: "Sign in",
  retry: "Try again",
  reload: "Reload applications",
  review: "Review your session"
};

const messages = {
  loading: { title: "Loading applications…", description: "Checking your access and reading the current collection." },
  expired: { title: "Sign in to view applications", description: "Sign in again to continue." },
  forbidden: { title: "Application access is restricted", description: "Ask your administrator for permission to read applications." },
  unavailable: { title: "Applications are unavailable", description: "Previous results have been hidden. Try again to reload the last search." }
};

export function pageSummary(page: number, count: number) {
  return `Page ${page} · ${count} ${count === 1 ? "application" : "applications"}`;
}

/** Empty later pages can result from another administrator changing the collection. */
export function resultMessage(state: ApplicationState, filtered: boolean, retired: boolean) {
  if (state.kind !== "ready") return messages[state.kind];
  if (state.items.length) return {
    title: retired ? list.retired : list.registered,
    description: pageSummary(state.page, state.items.length) +
      (retired ? " permanently retired with history retained." : " currently registered with your identity provider.")
  };
  if (state.page > 1) return { title: "This page is empty", description: "Choose Previous to return to the preceding page." };
  if (filtered) return { title: "No matching applications", description: "Try a different client ID prefix." };
  return retired
    ? { title: "No retired applications", description: "Permanently retired applications will appear here with their history retained." }
    : { title: "No registered applications", description: "Applications will appear here once registered." };
}
