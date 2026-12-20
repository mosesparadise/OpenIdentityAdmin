# Check managed application configuration

Use this diagnostic to investigate a registration or verify a correction. It examines managed applications on one Platform database, including disabled applications that may return to service. Retired registrations and native registrations without a managed policy are outside the report.

## Run a page

Use a trusted operator host with the matching Migrator build. Set `Database__Provider` to `PostgreSql` or `SqlServer`. Inject `ConnectionStrings__platform` from the secret store with read access to the Platform migration history, application metadata, catalogue and system bindings. Leave runtime role provisioning off. No session database credential is needed. Use a dedicated command environment and always specify the operation. The Migrator defaults to upgrade if no operation or health settings are supplied.

```sh
dotnet IdentityPlatform.Migrator.dll --Operation check-configuration --ConfigurationHealth:Page 0
```

The page defaults to zero. Use decimal integers from 0 through 65535 with no sign or leading zeros. Treat the output as private operational data. A successful invocation writes one JSON object, for example

```json
{"observedAt":1700000000,"page":0,"examined":2,"hasMore":false,"findings":[{"applicationId":"00000000-0000-4000-8000-000000000001","rules":["MissingPkce"]}]}
```

- `observedAt` is the UTC Unix second sampled for this page. `examined` counts up to 16 applications, including those without findings. `applicationId` is the internal management record ID. Use the authorized application details view to investigate it. Keep client names, credential material, callback URLs and connection strings out of tickets.
- While `hasMore` is true, increment the page. Each invocation uses its own serializable read and rolls it back before producing output. Changes to the application set can move records between pages. For a complete inventory, use a consistent restored copy or pause registration changes and start from zero. Deep pages can cost more and serializable reads can compete with writes.
- Exit 0 means the page completed. Check `findings` even on success. Exit 2 indicates invalid command configuration. Exit 1 indicates an incomplete check. Discard incomplete output, verify provider, read access, migration history and registration ownership, then retry the page. A missing native application, a misowned system registration, an unsupported record ID, unreadable or oversized metadata, the 60-second deadline or data beyond the last addressable page can prevent a result. Never mark an issue resolved on a failed or incomplete read.

## Investigate the rules

| Rule | What to check |
| --- | --- |
| `UnsafeRedirect` | Restore the profile's exact canonical HTTPS callback set. Remove duplicates. Native clients require eligible DNS links. Only secret-based web clients may have one separate, query-free logout return with the logout endpoint. Machine and device clients have no callbacks. |
| `MissingPkce` | Restore the explicit proof-key requirement on web, browser and native applications. Investigate any unexpected authorization-code grant or response containing code on a machine or device client. Global S256 enforcement remains in effect. |
| `InvalidScopeReference` | Check spelling, reserved names, duplicates, enabled catalogue entries, resource bindings and audience status. Machine scopes must be API scopes. |
| `ExpiredCredential` | Replace the affected secret or approved key through the authorized procedure. Expiration includes equality with the later of sampled UTC and the stored application time watermark. Verify clock synchronization before retrying. |
| `ExcessiveTokenLifetime` or `InvalidTokenLifetime` | Restore the issuer defaults. An unsupported, duplicate, nonpositive or malformed lifetime takes precedence over a long duration. The ceilings are 60 seconds for authorization codes, 300 for access, identity and request tokens, 600 for device and user codes, and 28,800 for refresh tokens. |

Run the check again after an authorized correction. The command never changes registrations or stores a finding history. A clean page covers only these five rules. Issuance independently checks the complete descriptor, permitted settings, clock rollback, key approval and grant policy. Passing a lifetime comparison does not authorize an override. If management cannot load the affected registration, escalate to the platform owner for controlled recovery.

## Schedule durable evaluations

The Worker can persist findings independently of the read-only command. It is disabled by default. Enable this only in an authorized environment.

1. Stop older processes for the coordinated schema upgrade. Back up the Platform database and verify recovery. Apply the matching Migrator upgrade for the selected provider. The Platform migration adds `ConfigurationJob` and `ConfigurationIssue`. It leaves the sessions schema and existing registrations unchanged. Downgrade is blocked once either new table contains rows. EF can commit an empty migration downgrade before an older migration refuses to roll back. After an interrupted downgrade, check the applied history before restarting services. Recover from a verified backup or use a reviewed forward fix if necessary.
2. Use the existing Worker identity and Platform connection. Evaluation needs read access to the same metadata as the diagnostic, read/insert/update on both new tables and delete on `ConfigurationJob` for retirement. Keep database clocks and Worker hosts synchronized. No registration write privilege or issuer key is needed by the evaluator.
3. Set `ConfigurationHealth__Enabled=true` **only for Worker** and restart it. Keep `ConfigurationHealth__Page` exclusive to Migrator. Each host rejects the other setting. Multiple Worker replicas may run concurrently. To pause evaluation, remove the Worker setting or set it to `false` and restart. Existing rows survive. Stopping evaluation does not disable the diagnostic.
4. Verify exact schema readiness and monitor the job table for advancing completion times and overdue attempts. Check the fixed Worker warning for incomplete evaluations. Do not move the schedule forward manually. Repair underlying data or connectivity through the authorized owner, then confirm the next successful run. The read-only command can help diagnose a problem immediately but never updates stored findings.

### Schedule and failure behavior

The Worker walks at most 16 policies per page in primary-key order, with a shared 30-second deadline. It pauses five seconds between full pages and one minute after exhaustion or a discovery failure. The cursor restarts at the beginning on restart or exhaustion. A new application behind the cursor waits for the next sweep. Successful evaluations become eligible again after one hour. Completion also depends on sweep duration and deployment load. Monitor lag.

Each claim reserves a 90-second lease before any rule is evaluated. No replica can take over until the next due time. Interrupted or failed evaluations consume an attempt and leave the previous issues unchanged. After three consecutive attempts, the next cycle waits one hour from the third claim. This delay never extends the lease. A successful commit resets the counter. A permanently retired application loses its job after lease expiry. Its findings remain historical and should be excluded from active totals by joining to the current application policy.

### Interpret stored observations

`ConfigurationJob.CompletedAt` is the last successful evaluation, in UTC Unix seconds. An absent or null completion gives no evidence of health. Positive `Attempts` can indicate running, interrupted or unsuccessful work. Check `ClaimedAt` and `DueAt` before investigating a stalled job. An unsupported or noncanonical registration ID must be corrected through the platform owner before scheduling.

`ConfigurationIssue` uses the exact management application ID and a stable rule number. Version 1 maps 1 to redirect safety, 2 to PKCE, 3 to scope references, 4 to expiry and 5 to token lifetime. The last rule can change between invalid and excessive without opening a second issue. `Reason` holds the latest detected rule code. `FirstSeenAt` survives reopening, `OpenedAt` starts the current or latest episode and `LastSeenAt` records the latest detection. `ResolvedAt` stays null while open. `Occurrences` counts each opening once, including the first. This summary does not retain a timeline of every transition.

Resolution requires a successful evaluation of that exact application with the rule clear. After repairs, verify both the completion time and the issue's resolution time. Missing records, a failed page, permanent retirement and a clean report for another application cannot resolve a finding. Restrict access to the same operators who can inspect the affected records.

## Investigate in the administrator console

Sign in and open **Configuration health** at `/configuration-health`. The live `configuration.read` permission governs every page. Use the application management GUID to isolate a record. Select **Open findings** with a rule to see current failures of that rule. **Resolved history** with a rule selects earlier failures now cleared. The token lifetime filter includes invalid and excessive settings. An application can have both open and resolved issues across rules.

- Counts cover only the displayed page of up to ten records. Active counts exclude retired applications. The page is a bounded operational view. SQL Server locking reads can overlap a worker commit. Refresh to confirm a recent change. Paging through changing records does not produce a consistent estate inventory.
- **Not checked** means no successful result is available. **No open findings** describes the last completed check. A running or interrupted attempt may coexist with a prior result. Check the UTC timestamps. An eligible time does not guarantee that a Worker is enabled or running.
- Expand **Finding history** for the last episode and occurrence count. Follow **View application** with `applications.read`, or **View audit history** with `audit.read`. Each destination verifies its own authority. The audit view initially searches the previous seven days by target. Extend the interval if needed. The selector uses a local fragment that the destination removes.
- After correcting the application, select **Check now** and review the ID before **Confirm check**. This needs both `configuration.read` and `configuration.evaluate` plus recent MFA. The check runs synchronously even if scheduling is off. It evaluates all five fixed rules, records `ApplicationConfigurationEvaluated` and updates the next scheduled check. It does not edit the registration. Refresh and check the latest completion and resolution times. A corrected application may leave a filtered page.

### Versioned operations and recovery

GET `/api/v1/configuration-health` accepts optional single-valued `application`, `state`, `rule` and `cursor`. Follow the returned cursor with unchanged filters. A target lookup has no cursor. POST `/api/v1/configuration-health/{id}/evaluations` takes only `{"confirmed":true}` and one strong If-Match value formed by double-quoting the application ID, a period and the observed job revision. Use the exact revision returned even when no check has succeeded. Browser routes use the `/bff` prefix and the application-purpose anti-forgery proof on POST. Capability flags guide navigation only. The API checks permissions and original deadlines independently.

On 409 wait for the active lease. On 412 or 428 refresh and review the observation. An absent or retired target cannot be checked. On authentication or access failure reestablish the required authority. On timeout, lost response or 503, check the current page and audit history before considering another request. A first-job insert race can fail closed with 503. Never automatically repeat a write. Unreadable metadata also blocks completion. Preserve earlier evidence while investigating through the approved operator channel.
