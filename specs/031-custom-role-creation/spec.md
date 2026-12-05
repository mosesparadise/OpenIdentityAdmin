# Create an empty custom Identity role

An administrator opens Roles, supplies a name and creates a role that can be found in the directory. The only editable field is the name. Creating the role confers no membership, claims or permissions.

1. The direct API and cookie-backed browser require current persisted `roles.write` and MFA verified within the previous five minutes. A read grant alone cannot create a role.
2. Create one native Identity role and one audit event atomically. Reserved names, duplicate normalized names and exhausted catalogue capacity cannot change persistent state. Concurrent writers share the same capacity and namespace.
3. Preserve existing role names. New names must be complete, bounded Unicode with no control characters or padding. Compare normalized names and reserve all built-in names even when a built-in row is absent.
4. On success the browser confirms creation. Denial, expiry, invalid input and an indeterminate response have distinct feedback. Mutations are never automatically replayed.

[FR-06 and FR-11](../../docs/approved-v0.2/00-prd.md)
