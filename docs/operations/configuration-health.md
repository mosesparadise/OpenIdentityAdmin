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
