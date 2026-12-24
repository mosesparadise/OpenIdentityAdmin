export const directory = {
  title: "User directory",
  empty: "No matching users",
  noMatches: "Try a shorter username prefix or clear the search.",
  noUsers: "No users are listed for your current access.",
  prefix: "Username starts with",
  manageHint: "Enter an exact user ID. Press Enter to manage roles. Each action checks your access separately.",
  reviewHint: "Enter an exact user ID. Press Enter to review deletion. Deletion requires a separate confirmation.",
  invalid: "Use a valid user ID without slashes or control characters. A single or double dot is not a user ID.",
  retry: "Try again",
  signIn: "Sign in",
  page: "Page",
  user: "user",
  users: "users",
  create: "Create user",
  previous: "Previous",
  next: "Next",
  reload: "Reload users",
  known: "Known user ID",
  id: "User ID",
  roles: "Manage roles",
  claims: "Manage claims",
  disable: "Disable account",
  unlock: "Unlock account",
  recover: "Request account recovery",
  review: "Review deletion",
  check: "Check deletion job"
} as const;

export const table = {
  region: "User directory table",
  caption: "Users, page",
  name: "Username",
  id: "User ID",
  status: "Status",
  edit: "Edit",
  roles: "Roles",
  claims: "Claims",
  disable: "Disable",
  unlock: "Unlock",
  recovery: "Recovery",
  delete: "Delete",
  enabled: "Enabled",
  disabled: "Disabled",
  noEdit: "Editing unavailable",
  editFor: "Edit ",
  unavailable: "Unavailable",
  rolesFor: "Manage roles for ",
  manageRoles: "Manage roles",
  claimsFor: "Manage claims for ",
  manageClaims: "Manage claims",
  disableFor: "Disable ",
  unlockFor: "Unlock ",
  requestFor: "Request recovery for ",
  request: "Request recovery",
  deleteFor: "Delete "
} as const;

export const profileText = {
  hint: "Required. Use 1–256 letters (A–Z), digits, dots, underscores, hyphens, plus signs or @ signs.",
  edit: "Edit user",
  loading: "Loading user…",
  saving: "Saving user…",
  review: "Review the highlighted fields",
  id: "User ID",
  enabled: "Enabled",
  disabled: "Disabled",
  credential: "The new user will need a sign-in credential before they can sign in.",
  username: "Username",
  email: "Email address",
  emailChange: "Optional. Changing the address clears its confirmation.",
  emailNew: "Optional. The address starts unconfirmed.",
  save: "Save changes",
  create: "Create user",
  cancel: "Cancel",
  reload: "Reload user",
  signIn: "Sign in",
  back: "Back to users"
} as const;

export const actionText = {
  cleared: "The account view was cleared. Reload its current status.",
  sent: "Recovery request received.",
  unlocked: "Sign-in lock cleared.",
  done: "Account disabled.",
  recover: "Request account recovery",
  unlock: "Unlock account",
  disable: "Disable account",
  recoveryEffect: "The issuer can send recovery instructions to the account holder’s verified email. Sending this request keeps existing access active. Completing the reset ends issuer sessions and revokes existing grants and revocable tokens.",
  unlockEffect: "This account is locked after failed sign-in attempts. Clearing the lock allows sign-in again. Existing sessions that are still valid can resume.",
  disableEffect: "Sign-in and token renewal will stop. Local sessions and active grants will be revoked. APIs that validate tokens offline may accept an existing access token until it expires, plus their allowed clock skew.",
  reason: "Reason for disablement",
  choose: "Select a reason",
  offboarding: "Offboarding",
  security: "Security",
  requesting: "Requesting…",
  confirmRequest: "Confirm recovery request",
  unlocking: "Unlocking…",
  confirmUnlock: "Confirm unlock",
  disabling: "Disabling…",
  confirmDisable: "Confirm disablement",
  cancelRequest: "Cancel recovery request",
  cancelUnlock: "Cancel unlock",
  cancelDisable: "Cancel disablement",
  disabled: "This account is already disabled.",
  noLock: "This account has no active sign-in lock.",
  loading: "Loading account status…",
  reload: "Reload account status",
  back: "Back to users"
} as const;

export const deletionText = {
  cleared: "This view was cleared. Reload to continue.",
  job: "Deletion job",
  account: "Delete account",
  sending: "Submitting request…",
  loadingJob: "Loading deletion job…",
  loadingReview: "Loading deletion review…",
  resumeQuestion: "Resume cleanup of this deletion job under your current authority?",
  deleteQuestion: "Permanently delete this account? You cannot undo this action.",
  cancelResume: "Cancel resumption",
  cancelDelete: "Cancel deletion",
  resume: "Resume cleanup",
  delete: "Permanently delete account",
  review: "Review resumption",
  continue: "Continue to confirmation",
  refresh: "Refresh job status",
  signIn: "Sign in",
  reload: "Reload deletion review",
  check: "Check deletion job",
  back: "Back to users",
  name: "Username",
  id: "User ID",
  status: "Sign-in",
  enabled: "Enabled",
  disabled: "Disabled",
  impact: "Once accepted, deletion blocks sign-in, new token issuance, renewal and account recovery. Platform-owned APIs deny access within five seconds. Cleanup revokes local sessions and grants. An API that validates tokens offline may accept an existing token until it expires, plus its allowed clock skew. External applications control their own sessions.",
  retention: "Cleanup removes the live profile, contact details, sign-in credentials, claims and memberships. The username remains reserved until cleanup completes. The original user ID stays reserved permanently. The job stays available throughout cleanup and for the configured retention period after completion. Sanitized audit events follow the audit retention policy.",
  jobId: "Job ID",
  completed: "Cleanup is complete. The old account has released its username. A new account gets a new user ID.",
  blocked: "The account remains blocked and the username stays reserved.",
  eligible: "An authorized administrator with recent MFA can resume this job.",
  pending: "Cleanup is pending."
} as const;

export const messages = {
  loading: "Loading users…", expired: "Sign in to view users",
  forbidden: "User access is restricted", unavailable: "Users are unavailable"
};

export const problems = {
  expired: ["User editing has expired", "Return to the directory to check your access. Sign in again if your session has ended."],
  forbidden: ["User editing is restricted", "Saving users requires user-management permission and a recent MFA sign-in."],
  missing: ["User could not be found", "Return to the directory to check the current users."],
  invalid: ["User details could not be accepted", "Review the username and email address before submitting again."],
  protected: ["This user is protected", "Profile editing is available only for ordinary accounts. Return to the directory to choose another user."],
  conflict: ["User could not be saved", "Review the username and email for conflicts. Only ordinary accounts can be edited here."],
  stale: ["User has changed", "Reload the user to review the latest details before editing again."],
  unavailable: ["User editor is unavailable", "Return to the directory and try opening the editor again."],
  cleared: ["User editor was cleared", "Return to the directory to start again."],
  unknown: ["Save could not be confirmed", "Your change may have been saved. Check the directory and current user details before submitting again."]
} as const;

export const labels = { pending: "Pending", completed: "Completed", "intervention-required": "Intervention required" };

export const membership = {
  expired: "The membership view has expired. Reload to continue.",
  cleared: "The membership view was cleared.",
  limit: "This account has reached its role limit. Remove a role before assigning another.",
  removed: "Role removed.",
  added: "Role assigned.",
  heading: "Role memberships",
  id: "User ID",
  assigned: "Assigned roles",
  remove: "Remove",
  empty: "No roles assigned.",
  fromUser: ") from this user?",
  removing: "Removing…",
  confirm: "Confirm removal",
  cancel: "Cancel removal",
  custom: "Custom role ID",
  help: "Use the ID of a custom role from the Roles directory.",
  invalid: "Enter an existing role ID that is not already assigned.",
  assigning: "Assigning…",
  assign: "Assign role",
  loading: "Loading memberships…",
  reload: "Reload memberships",
  back: "Back to users"
} as const;

export const claims = {
  expired: "The claims view has expired. Reload to continue.",
  cleared: "The claims view was cleared. Reload to continue.",
  added: "Claim assigned.",
  exhausted: "All values for this type are assigned. Choose another claim type.",
  heading: "User claims",
  assigned: "Assigned claims",
  empty: "No claims assigned from this catalogue.",
  unconfigured: "No claim types are configured.",
  limit: "The account has reached its claim assignment limit.",
  loading: "Loading claims…",
  reload: "Reload claims",
  back: "Back to users",
  assign: "Assign",
  to: "to",
  cancel: "Cancel assignment",
  saving: "Assigning…",
  confirm: "Confirm assignment",
  type: "Claim type",
  chooseType: "Select a claim type",
  value: "Claim value",
  chooseValue: "Select a claim value",
  review: "Review assignment"
} as const;

export const claimFeedback = {
  unknown: "The assignment could not be confirmed. Reload claims to check the account.",
  rejected: "The assignment was rejected. Reload claims and select a current option.",
  signIn: "Sign in again and reload the account’s claims.",
  denied: "Viewing claims requires user-management permission. Assignment also requires recent MFA.",
  missing: "The account could not be found.",
  conflict: "Claim assignment is unavailable for this account or selection. Reload its claims.",
  stale: "The account or claim catalogue has changed. Reload claims and review the assignment again.",
  unavailable: "Claims are unavailable. Reload to try again."
} as const;

export const deletionFeedback = {
  unknown: "The request outcome is unknown. Check the deletion job before continuing.",
  interrupted: "Sign in again, then check the deletion job for this user ID.",
  rejected: "The request was rejected. Reload and review the details.",
  signIn: "Sign in again to continue.",
  denied: "Account deletion requires deletion permission. Deleting or resuming cleanup also requires recent MFA.",
  missingJob: "No deletion job was found for this user ID.",
  missing: "The account is unavailable. Check whether it has a deletion job.",
  stopped: "Cleanup cannot be resumed in its current state. Check the deletion job.",
  conflict: "Deletion is unavailable for this account.",
  staleJob: "The deletion job changed. Check its status before resuming.",
  stale: "The account changed. Reload and review it before deleting.",
  jobUnavailable: "Deletion job status is unavailable.",
  unavailable: "The deletion review is unavailable.",
  expired: "The deletion view has expired. Reload to continue."
} as const;

export const actionFeedback = {
  unknownRecovery: "Recovery could not be confirmed. Reload the account before trying again.",
  unknownUnlock: "Unlock could not be confirmed. Reload the account status before trying again.",
  unknownDisable: "Disablement could not be confirmed. Reload the account status before trying again.",
  recoveryDenied: "Requesting recovery requires the recovery permission and recent MFA.",
  recoveryConflict: "Recovery is unavailable for this account.",
  recoveryUnavailable: "Recovery is unavailable. Reload the account to try again.",
  unlockRejected: "The unlock request was rejected. Review the account again.",
  disableRejected: "The disablement request was rejected. Reload and review the account.",
  signIn: "Sign in again and review the current account status.",
  unlockDenied: "Unlock requires permission to unlock users and recent MFA.",
  disableDenied: "Account disablement requires permission to disable users and recent MFA.",
  unlockConflict: "This account has no eligible sign-in lock to clear.",
  disableConflict: "This account is unavailable for disablement.",
  stale: "The account changed. Reload and review its current status.",
  unavailable: "Account status is unavailable. Reload to try again."
} as const;

export const membershipFeedback = {
  unknown: "The membership change could not be confirmed. Reload memberships before trying again.",
  rejected: "The request was rejected. Check the role ID and reload memberships.",
  interrupted: "Sign in again and check the user’s memberships before resubmitting.",
  signIn: "Sign in again to manage memberships.",
  denied: "Managing memberships requires user-management permission. Changing roles also requires recent MFA.",
  missing: "The requested user or role could not be found.",
  conflict: "The membership change is unavailable for this account or role. Review its current memberships. Check that the username is valid in the profile editor.",
  stale: "Memberships have changed. Reload and review them before changing a role.",
  unavailable: "Memberships are unavailable. Reload to check again."
} as const;

export const profileValidation = {
  name: "Use 1–256 letters (A–Z), numbers, dots, underscores, hyphens, plus signs or @ signs.",
  email: "Enter one email address of up to 256 characters, or leave it blank."
} as const;

export const profileFeedback = {
  updated: "User updated.",
  created: "User created."
} as const;
