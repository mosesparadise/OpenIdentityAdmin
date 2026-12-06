# Remove a custom role from an ordinary user

FR-05 and FR-06 allow an administrator with current `users.write` and recent MFA to remove a selected existing custom role in **Users → Manage roles**. Show the selected role and require confirmation. Removing the last assigned role leaves an empty set. Preserve the role, its other members, all other memberships and account fields except the two native stamps.

Use the assignment eligibility rules, including the protected pilot, reserved identities and privileged claims. Require the reviewed membership ETag and account-purpose antiforgery for a browser write. A stale observation returns 412. An absent edge for an existing eligible role with the current version returns 409. A failed write preserves the original state and audit history.
