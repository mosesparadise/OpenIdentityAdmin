export const inventory = {
  unauthenticated: "Sign in again to inspect issuer certificates.",
  denied: "You do not have permission to inspect issuer certificates.",
  elapsed: "This observation expired. Refresh to check access.",
  scope: "This read-only snapshot covers one issuer instance. It cannot establish revocation status or availability across the deployment.",
  filters: "Filters change only the list. Expiry totals cover all certificates, including those whose validity has not started.",
  urgent: "Review active certificates with the issuer operator now.",
  attention: "Review overlap and retention with the issuer operator before removing any certificate.",
  clearWindow: "No expiry alerts for the next 30 days.",
  showing: "Showing",
  of: "of",
  certificates: "certificates",
  number: "certificate number",
  checking: "Checking session…",
  retry: "Retry session check",
  signIn: "Sign in to inspect certificates",
  utc: "UTC",
  validFrom: "Valid from",
  until: "until",
  fingerprints: "SHA-256 fingerprints",
  for: "for",
  certificate: "Certificate",
  publicKey: "Public key (SPKI)",
  heading: "Issuer certificates",
  refresh: "Refresh inventory",
  loading: "Loading inventory…",
  captured: "One reporting instance · Captured",
  checked: "· Checked",
  alerts: "Expiry alerts for all certificates",
  all: "All certificates",
  expiring: "Expire within 30 days",
  expired: "Expired",
  roles: "Role describes configuration. Validity is checked at the observation time. Active certificates are configured for new operations. Staged certificates are prepared for rotation. Retiring certificates may still be needed to verify or decrypt older data.",
  purpose: "Purpose",
  allPurposes: "All purposes",
  role: "Configured role",
  allRoles: "All roles",
  validity: "Validity",
  allStatuses: "All statuses",
  clear: "Clear filters",
  empty: "No certificates match these filters."
} as const;

export const purposes = { Signing: "Token signing", Encryption: "Token encryption", Wrapping: "Data Protection wrapping" };
export const states = { NotYetValid: "Not yet valid", Valid: "Valid", Expiring: "Expires within 30 days", Expired: "Expired" };
export const unavailable = "Issuer inventory is unavailable. Check the reporting instance and refresh.";

export const roles = { Active: "Active", Staged: "Staged", Retiring: "Retiring" } as const;
