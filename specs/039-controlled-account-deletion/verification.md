# Operate controlled account deletion

Open **Users** and select the ordinary account, or open the deletion review by its exact user ID. Check the username and ID before confirming. Execution requires the current `users.delete` grant and recent MFA. Both enabled and disabled ordinary accounts are eligible. Bootstrap accounts, including the issuer’s fixed pilot bootstrap identity, and privileged or enrolled administrator accounts are protected.

## Follow a deletion

| Status | Operator action |
| --- | --- |
| Pending | Acceptance has blocked the former subject and reserved the username. The Worker processes the job in batches. Read status again to follow progress. |
| Intervention required | An authorized operator reviews the paused job and explicitly resumes it with recent MFA. The subject remains blocked. Changes to protected target classification need investigation before resumption. |
| Completed | The old live profile and credentials are gone. The username can be assigned to a new identity under the normal username rules. The replacement gets a fresh subject and establishes its own mailbox verification. |
| Response interrupted | Use the original subject ID to read job status. Refresh a stale review before making another decision. The workspace never automatically repeats the destructive request. |

Management clients read `GET /api/v1/users/{id}/deletion` and retain its strong ETag. Send the ETag in `If-Match` on a bodyless `DELETE /api/v1/users/{id}`. On `202 Accepted`, use the returned status URL. An authorized client can also read `GET /api/v1/users/{id}/deletion-job` by the original subject ID after directory removal. A paused job has its own current ETag for a bodyless conditional `POST /api/v1/users/{id}/deletion-job/resume`. Scalar and Swagger UI show these operations under the caller’s current permissions.

## Data and retention

| Record | Outcome |
| --- | --- |
| Native Identity account | Acceptance disables sign-in and rotates the security and concurrency stamps. Completion removes the profile, password hash, names and addresses, native user tokens, passkeys, logins, claims and memberships. |
| Recovery and issuer interactions | Acceptance invalidates recovery work. A message already in flight can arrive, but its code is unusable. Cleanup removes subject-bound issuer interactions and local sessions. |
| Native authorizations and tokens | The Worker revokes eligible subject-bound records and scrubs sensitive payloads, reference selectors and consent properties. Historical redeemed records retain their terminal state. Other subjects’ access is independent even when they share an email address. |
| Operational job | The default retention is 30 days after completion. Configure `AccountDeletion__StatusRetentionDays` consistently on the API and Worker, from 1 to 3,650 days. Completed status expires at the configured deadline. Pending and paused jobs retain their receipts. |
| Permanent evidence | A separate one-column reservation preserves the opaque subject ID. Sanitized security audits follow the deployment’s audit retention policy. The reservation survives expiry of the job receipt. |
| External systems and archives | Previously issued tokens accepted by offline validators are bounded by expiry and accepted clock skew. Relying-party sessions, delivered emails, backups and archived logs follow their respective owners’ policies. Eligible ordinary accounts cannot hold a legitimate administrator BFF session. The BFF owns any legacy encrypted ticket rows in its separate store. Their authority expires under its idle and absolute deadlines. The deletion Worker has no credentials for that store. Physical cleanup of legacy BFF rows belongs to the deployment’s session-store maintenance. |

## Upgrade, downgrade and disaster recovery

Drain the previous issuer, management services and Worker for the schema change, then apply the platform migrations and start the updated binaries. The previous software expects the exact v1 platform permission set. Grant the platform runtime principal SELECT and INSERT on the permanent reservation table, and deny UPDATE and DELETE on that table. The local PostgreSQL and SQL Server provisioners apply these restrictions. On an initialized v1 installation, the migration verifies the existing PlatformAdministrator bundle and adds exactly `users.delete` there. The original bootstrap receipt and current specialist choices are preserved. The role stamp and governance authority revision change so an outstanding authority review can be refreshed. The Migrator refuses incompatible bootstrap state for operator investigation. A downgrade is refused once a retired subject or deletion job exists, or a new-format bootstrap receipt would be unreadable by the older release.

Keep a protected recovery record of accepted subject IDs outside the database backup’s failure domain, using the deployment’s protected backup, transaction-log or security-audit facilities. Handle these IDs as sensitive evidence. Before restoring service:

1. Keep user traffic, recovery delivery and credential issuance isolated. Assemble the complete set of accepted deletions through the recovery point, including decisions accepted after the selected backup. A missing interval requires investigation.
2. Compare the accepted subjects to the restored permanent reservations by exact opaque ID. Verify that reservations for pending or paused jobs still block access. Completed subjects must have neither a live Identity account nor usable credentials. Compare by subject even if a username has since been assigned again.
3. If reservations or accepted decisions are missing, recover the later transactions or restore an appropriate protected copy. Reconcile outstanding work on the original subjects. Require a successful check of already completed and interrupted deletions before reopening issuance and recovery. Preserve the comparison result and its recovery point using the deployment’s audit process.

### Check each trusted deletion against the restored database

For each original subject, obtain the latest independently witnessed phase through the recovery point. An accepted deletion can legitimately have finished since its acceptance. A recorded completion requires completed state even when the operational receipt has expired. Keep the database isolated from application and Worker writes for the whole comparison.

Run the version-matched [reconciliation query](restore-check.sql) once per checkpoint through an existing read-only platform connection. It takes the exact subject and a numeric completion flag as bound parameters. In this PowerShell example, `$connection` is an open deployment-provided native connection and `$checkpoint` comes from the protected external record with `SubjectId` and `Phase` fields. Run from the repository root.

```powershell
$ordinal = switch ($connection.GetType().FullName) {
    'Npgsql.NpgsqlConnection' { '"C"' }
    'Microsoft.Data.SqlClient.SqlConnection' { 'Latin1_General_100_BIN2' }
    default { throw 'Unsupported restore provider' }
}
$completed = switch -CaseSensitive ($checkpoint.Phase) {
    'accepted' { 0 }
    'completed' { 1 }
    default { throw 'Unknown checkpoint phase' }
}
if ([string]::IsNullOrWhiteSpace($checkpoint.SubjectId)) { throw 'Missing checkpoint subject' }
$sql = Get-Content -Raw 'specs/039-controlled-account-deletion/restore-check.sql'
$command = $connection.CreateCommand()
try {
    $command.CommandText = $sql.Replace('__ORDINAL__', $ordinal)
    $subject = $command.CreateParameter()
    $subject.ParameterName = 'subject'
    $subject.DbType = [System.Data.DbType]::String
    $subject.Value = $checkpoint.SubjectId
    [void] $command.Parameters.Add($subject)
    $phase = $command.CreateParameter()
    $phase.ParameterName = 'completed'
    $phase.DbType = [System.Data.DbType]::Int32
    $phase.Value = $completed
    [void] $command.Parameters.Add($phase)
    $outcome = $command.ExecuteScalar()
    if ($outcome -cne 'match') { throw "Deletion reconciliation failed ($outcome)" }
} finally {
    $command.Dispose()
}
```

A match requires the permanent reservation and either a disabled account with pending or paused work, or a fully removed account with completed or pruned status. The completion check also looks for remaining issuer sessions, interactions, recovery work and usable or unscrubbed native grants. A missing reservation, an earlier phase than the checkpoint, a mismatched state or a query error keeps service isolated. Record the recovery point, count checked and outcome in the protected recovery record.

[Approved behavior and acceptance scenarios](spec.md) · [Delivery register](tasks.md)

## Local verification

The PostgreSQL and SQL Server upgrade scenarios passed against the previous schema. They exercised the permission grant, preserved an existing specialist-role change, refused incompatible authority and prevented a downgrade that would discard a permanent closure. The restore comparison detected an absent reservation, an active old profile, regression from a witnessed completion and a leftover usable token. It accepted a completed deletion after receipt pruning. Both providers also denied the runtime account permission to update or delete the permanent reservation.

The ordinary-account deletion journey passed on both providers. It checked a real owner password and recovery proof, immediate access loss, pause after an operator lost authority, resumption by a second administrator, audit rollback and username reuse with an independent replacement. Both providers also passed a two-worker contention case with 129 tokens and 129 claims, and a separate receipt-pruning case. All 2,471 host tests passed. A local Chromium 151 run completed the signed-in Users journey against PostgreSQL.

The native contract partition passed 65 cases. Six network-isolated host exports reproduced the contracts, all 48 contract-tooling tests passed, and all 190 frontend tests passed. A separate Chromium 151 check of the shipped UI with controlled HTTPS responses covered 30 keyboard, theme and reflow states at widths from 320 to 1280 pixels, with zero automated accessibility violations. The hosted workflow tracks the provider and pinned-browser acceptance for this change. [Feature PR and checks](https://github.com/mosesparadise/OpenIdentityAdmin/pull/197)
