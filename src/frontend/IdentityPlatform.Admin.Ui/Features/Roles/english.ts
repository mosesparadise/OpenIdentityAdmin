export const permissions = {
  heading: "Role permissions",
  role: "Role",
  id: "Role ID",
  loading: "Loading role permissions…",
  reload: "Reload permissions",
  back: "Back to roles",
  remove: "Remove",
  restore: "Restore",
  from: "from",
  to: "to",
  loss: "Members will lose this grant from the role. Another role may still grant them the same permission.",
  gain: "Members of this role will receive this permission.",
  expired: "The permission review has expired. Reload to continue.",
  cleared: "The permission review was cleared. Reload to continue.",
  removeGroup: "Granted — remove",
  restoreGroup: "Available to restore",
  hint: "Select a granted permission to remove it or a missing permission to restore it.",
  confirm: "Grants stay unchanged until you confirm at the issuer. Confirm the change with your password and authenticator code on the sign-in service.",
  cancel: "Cancel review",
  preparing: "Preparing…",
  proceed: "Continue to issuer",
  current: "Current grants",
  none: "This role currently has no granted permissions.",
  label: "Permission",
  choose: "Select a permission",
  review: "Review change"
} as const;

export const creation = {
  title: "Role creation",
  hint: "Use 1–256 characters without leading or trailing spaces.",
  created: "Role created.",
  cleared: "The form was cleared. Open it again to create a role.",
  create: "Create role",
  back: "Back to roles",
  description: "A new custom role starts with no members or permissions.",
  name: "Role name",
  invalid: "Enter a role name without leading or trailing whitespace or control characters.",
  busy: "Creating…",
  cancel: "Cancel"
} as const;

export const messages = {
  loading: "Loading roles…", expired: "Sign in to view roles",
  forbidden: "Role access is restricted", unavailable: "Roles are unavailable"
};

export const roles = {
  prefix: "Role name starts with",
  unavailable: "Permissions unavailable",
  noMatches: "Try a shorter role name prefix or clear the search.",
  noRoles: "No roles are listed for your current access.",
  help: "Enter the exact ID of a specialist role. Opening it checks your permission to review grants.",
  invalid: "Remove surrounding spaces, slashes or control characters. A single or double dot is not a role ID.",
  retry: "Try again",
  signIn: "Sign in",
  directory: "Role directory",
  empty: "No matching roles",
  page: "Page",
  role: "role",
  roles: "roles",
  create: "Create role",
  table: "Role directory table",
  caption: "Roles, page",
  name: "Role name",
  id: "Role ID",
  type: "Type",
  permissions: "Permissions",
  reserved: "Reserved",
  custom: "Custom",
  fixed: "Fixed bundle",
  none: "No product permissions",
  manageFor: "Manage permissions for ",
  manage: "Manage permissions",
  previous: "Previous",
  next: "Next",
  reload: "Reload roles"
} as const;
