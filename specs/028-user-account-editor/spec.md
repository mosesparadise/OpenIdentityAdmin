# Ordinary account creation and profile editing

An administrator in the Development Users workspace can create an ASP.NET Core Identity account and correct an ordinary account’s username or email. The directory continues to show the ID, username and enabled state to callers with `users.read`. Opening an individual profile, including its email, requires current `users.write` authority. Creating or updating it also requires recent MFA.

## Acceptance scenarios

1. An authorized writer submits a username and an optional email. Identity validates and normalizes the username. The account receives a stable ID. The administrator can find it again by username. An existing normalized username produces a conflict without a second account or audit event.
2. A writer opens an ordinary account and gets its current editable fields and version. The writer can change the username, replace the email or clear it. An email change clears its confirmation. An unchanged email keeps its confirmation. Credentials, roles, enrollment and enabled state are outside the form. A disabled ordinary account can have its profile corrected while remaining disabled.
3. If two editors load the same version, at most one can commit a change against it. A stale editor reloads the current profile before resubmission. Missing versions, invalid fields, duplicate names and requests that change nothing have explicit outcomes.
4. Administrator-enrolled, bootstrap-bound and reserved-role identities, including the caller, are protected from this editor. The server verifies the target and the caller’s current authority in the write transaction. Each committed mutation has a single sanitized audit event identifying its actor and target. Audit failure rolls back the change.
5. The browser keeps credentials server-side, submits writes through the same-origin BFF with antiforgery protection and discards private observations when authority expires. A keyboard user can reach, submit and leave the editor and recover from a stale version. PostgreSQL and SQL Server must exercise the same scenarios.

Account creation here provisions a record. Credential delivery, email confirmation and ordinary-user sign-in have their own milestones. M05-A also retains separate work for roles and claims, permission administration, disablement, unlock, controlled deletion and recovery initiation.

[Approved requirements](../../docs/approved-v0.2/00-prd.md) · [Management data contracts](../../docs/approved-v0.2/04-data-api-contracts.md) · [Directory](../027-user-directory/spec.md)
