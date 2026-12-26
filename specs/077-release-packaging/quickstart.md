# Prepare a release candidate

Use a trusted, reviewed checkout on Linux with glibc and Python 3.12, the repository .NET SDK and configured package feeds. Use a private build worker without deployment credentials. Keep the destination parent private. The output name must be new.

```bash
python3 scripts/test_release.py
umask 077
work=$(mktemp -d)
python3 -m scripts.product_release.publish "$work/hosts"
```

This command uses the committed HEAD for build inputs. Local edits, untracked files and existing build directories never enter the source snapshot. Review and commit intended source and asset changes before publishing. The tool restores locked dependencies for each project, publishes in Release mode without a native launcher and checks the entry assembly, dependency manifest and runtime configuration. It checks the BFF viewer notice against the archived notice. Promotion uses an atomic Linux rename that refuses replacement, including a concurrent empty directory. If an operation fails, choose a fresh output name when retrying. Keep build logs private.

| Directory | Process | Function |
| --- | --- | --- |
| issuer | IdentityPlatform.AuthServer | Authorization server and issuer pages |
| api | IdentityPlatform.Admin.Api | Management service |
| bff | IdentityPlatform.Admin.Bff | Administrator browser boundary and embedded UI |
| worker | IdentityPlatform.Worker | Background jobs |
| migrator | IdentityPlatform.Migrator | One-shot schema and explicit operator commands |

These outputs are build candidates only. Never use a development material directory, sample registration or development defaults to activate public services. Package checks do not demonstrate deployment readiness.

## Inspect the runtime payload

Before promotion the publisher checks the .NET runtime versions against Directory.Build.props, each active dependency graph and the corresponding nonempty assemblies. This includes the Unix SQL client, both provider adapters and both migration assemblies in the installer alone. The package check compares settings to the source snapshot, checks the top-level configuration sections and log levels and rejects unexpected file types, links and additional settings files. It does not authenticate arbitrary package bytes.

The checked-in wildcard AllowedHosts is a template value. Supply host restrictions at runtime. Direct hosting trusts no forwarding metadata. Configure a single trusted hop explicitly when required.

Run the following from the same source revision. The negative tests mutate temporary copies of the metadata with placeholder binaries. They also check the original files directly.

```bash
python3 scripts/test_release_contents.py "$work/hosts"
```

## Verify embedded assets

The publisher runs an SDK-only [metadata reader](../../scripts/product_release/ReadAssets.cs) against the output assemblies before promotion. It reads the CLI resource directory without loading the candidates. It rejects external, duplicate and out-of-bounds entries. The reported names and hashes must match all 14 BFF resources and 12 issuer resources. These include the seven generated React files, documentation shell, account styles and scripts and this build's seven compiled localization resources.

The publisher also compares both viewer assemblies and all seven encoded resources with the [reviewed renderer inventory](../../eng/contracts/vendor/activation-review-2026-12-22.json). Activation and authenticated HTTP responses have separate contract and browser tests. The [source verification](../../scripts/verify_admin_ui.py) independently checks the generated assets against the UI source.

```bash
python3 scripts/test_release_assets.py "$work/hosts"
```

## Verify a copy

Successful promotion prints a source commit and a SHA-256 digest. Retain those two values in a trusted build record separate from the candidate. The digest is an integrity reference. It cannot authenticate an untrusted publisher or replace signed provenance. In pull request builds the revision can be GitHub's test merge. Rebuild the selected main revision before release.

Copy the whole directory including release.json to a private new location. Verify with the two retained values and a trusted checkout of the tooling. Never take either value from the copied directory.

```bash
cp -a "$work/hosts" "$work/copy"
python3 -m scripts.product_release.manifest "$work/copy" --revision "$revision" --digest "$digest"
python3 scripts/test_release_manifest.py
```

The command regenerates canonical bytes from observed paths, including nested and empty directories, file sizes and SHA-256 values. It refuses links, shared file inodes, special files, extra top-level entries and mismatched bytes. The manifest excludes itself. A successful comparison covers names and file contents at that instant. Check permissions independently. Keep the directory private and quiescent between verification and use.

## Build local container images

Use a trusted private Linux AMD64 Docker engine and its default builder. Keep package inputs, the daemon and its cache isolated from untrusted workloads. Use the previous command's trusted revision and digest. This builds the five images sequentially with the platform's reviewed ASP.NET 10.0.16 digest. Registry read access is needed for a cold base image cache.

```bash
python3 scripts/test_release_images.py
python3 -m scripts.product_release.images "$work/hosts" --revision "$revision" --digest "$digest" > "$work/images.json"
```

Require a successful exit before using the receipt. Each context contains only one verified role. The builder copies without inherited file attributes, rechecks the private copy and normalizes permissions for root-owned files and a numeric non-root runtime user. The images contain the runtime and host payload only. Each uses the fixed dotnet entry point for its assembly. No tag, registry push, secrets or runtime configuration are supplied by this command.

The JSON receipt lists all five local image IDs and binds the set to the package digest and revision. Retain it separately with the trusted publication record. Failed builds can leave cached layers or untagged images. Dispose of the private worker after verification. Do not prune shared images.

The CI command `python3 scripts/prepare_release.py "$work/hosts"` combines publication and image preparation on a new path and writes product-images.json alongside the hosts directory. The images remain local to that worker.

## Inspect the loaded set

Protect the image receipt alongside the build record. Never use self-asserted image labels as the trust anchor. From the same trusted Docker engine and checkout run the following commands.

```bash
python3 scripts/test_inspect_images.py
python3 -m scripts.product_release.inspect_images "$work/hosts" "$work/images.json" --revision "$revision" --digest "$digest"
```

The [reviewed base](../../scripts/product_release/aspnet-base.json) records the Linux AMD64 filesystem layer hashes, environment and inherited labels from `docker image inspect` on the digest-pinned base. Review these together when servicing the runtime. Require its layer prefix followed by the working-directory and application layers, the exact numeric user and role command, an unchanged environment and the expected labels.

For each immutable local ID the inspector creates a network-disabled container without starting it. It reads the application archive, checks root ownership, file and directory modes, names and contents, and removes the container. The command requires enough private scratch space for one archive at a time. It verifies the complete application directory and selected image metadata. It cannot establish signed provenance or rule out unrelated changes elsewhere in the filesystem. The CI preparation command now performs these checks before writing the receipt.

## Rehearse restricted execution

Use the protected values from the preceding checks and only images from a trusted build. The command verifies the package and images again before starting the fixed probe.

```bash
python3 scripts/test_release_runtime.py
python3 -m scripts.product_release.runtime "$work/hosts" "$work/images.json" --revision "$revision" --digest "$digest"
```

The private rehearsal uses no network, host port, bind mount or shared IPC. It requires UID and GID 1654, a read-only root filesystem, a process limit, disabled core dumps, no added privileges, dropped capabilities and active seccomp filtering. The 64 MiB private temporary filesystem has mode 0700 with no execution, device or set-user-ID support. The probe checks the actual process and mounts, reads settings, lists runtimes and writes a marker under /tmp. A second start of the same container must find no marker. Docker-managed system mounts have their own permissions.

Logging to the Docker daemon is disabled for this disposable check. This is an isolation probe, with a fixed shell command in place of each service. Do not store durable keys, backups or databases on temporary storage. Review the deployment's network, persistent storage and redacted telemetry separately.

## Check production-mode startup settings

```bash
python3 scripts/test_production_hosts.py
python3 -m scripts.product_release.production "$work/hosts" "$work/images.json" --revision "$revision" --digest "$digest"
```

Use the trusted local builder. Image inspection and runtime rehearsals create containers with an empty private Docker client configuration so proxy settings from the build worker cannot become container environment variables. The approved rehearsal environment sets both .NET host models to Production, restricts the host name to a role-specific reserved name and binds the listener to loopback in an isolated network namespace. BFF receives only the synthetic administrator session connection. Other web hosts receive only the synthetic platform connection. These checks use an unreachable database address with no deployment credential. They do not exercise database availability.

Before start, require exact role arguments, environment and working directory. Refuse any added or changed entry, including duplicate keys, hosting hooks and automatic forwarding switches. A separate negative test adds exactly one development switch to the issuer, API or BFF and requires the specific startup denial, exit code 2 and no extra output. The pilot switch is tested on the issuer alone. The Worker does not implement either development profile. These rules apply to the candidate launcher. A deployment running the images directly needs its own enforced configuration and activation policy.

## Verify service startup and dormant routes

```bash
python3 scripts/test_release_services.py
python3 -m scripts.product_release.services "$work/hosts" "$work/images.json" --revision "$revision" --digest "$digest"
```

The issuer, API, BFF and Worker run their own packaged entry points for each provider configuration. The Migrator is a one-shot command and has no service listener. The probes stay inside each isolated network namespace. They use the configured Host header and no authentication or credentials. Only connection refusal during startup permits another liveness read. An unexpected HTTP response fails immediately.

Expect /alive to return 200 Healthy, /health to return 503 Unhealthy for the unavailable store and /alive to remain healthy afterward. Both health responses must be non-cacheable plain text. The [role-specific route samples](../../scripts/product_release/services.py) check that issuer protocol and account surfaces, management APIs, documents, viewers and browser pages remain absent with no redirect, cookie or challenge. The same process must stay alive throughout. The repository's production endpoint inventory tests complement these samples.

This is an intentional outage exercise. A production traffic router must never send requests to an instance with failed readiness. Testing positive readiness, authenticated features and public TLS requires separate configuration and evidence.

## Configure a single trusted HTTPS proxy

Leave the entire TrustedProxy section absent on a direct TLS listener. Keep framework automatic forwarding disabled in both hosting modes. The service defaults reject an enabled FORWARDEDHEADERS_ENABLED or ASPNETCORE_FORWARDEDHEADERS_ENABLED setting and incomplete, empty or unknown proxy settings at startup. The four services exit with code 2 and a fixed diagnostic.

For a separately configured private listener behind one proxy, set these values per service before startup. The example uses documentation addresses and a non-default external port.

```text
AllowedHosts=issuer.example.test
TrustedProxy__Address=192.0.2.9
TrustedProxy__Authority=issuer.example.test:8443
```

Use the exact canonical unicast peer IP seen on the socket. Restrict access to that peer at the network layer and protect the upstream transport with authenticated TLS. Keep each public HTTPS authority aligned with issuer, origin, redirect and passkey configuration. Use lower-case ASCII DNS names and omit port 443. Set AllowedHosts to that one hostname without the port. Restart after changing the policy.

At the edge, validate TLS and the external authority. Discard client forwarding metadata. Set Host to the exact configured authority and send just one X-Forwarded-Proto value of https and one X-Forwarded-For value containing the actual client's canonical IP without port. Preserve the path. Never append to existing values or pass through Forwarded, X-Real-IP, X-Original-* or other X-Forwarded-* headers. Multiple proxies, alternate authorities and prefix rewrites are unsupported. Apply the same rules to health probes. Keep management and worker listeners private.

The [startup filter](../../src/aspire/IdentityPlatform.ServiceDefaults/Features/TrustedProxy/ProxyFilter.cs) denies mismatches with a non-cacheable 400 before application middleware. It consumes both headers, restores HTTPS and the client IP and clears the unknown client port. It never derives the authority from forwarding headers. The [host tests](../../tests/backend/IdentityPlatform.Host.Tests/Features/TrustedProxy/) exercise both hosting models. The restricted package rehearsal remains a direct, isolated smoke test. A deployed edge still needs independent transport, network and origin verification.

## Rehearse fresh installation

Run on a private Linux worker with the default local Docker engine and .NET runtime. Use a disposable worker authorized for SQL Server Developer test use. The [installation exercise](../../scripts/product_release/installation.py) uses the repository's pinned PostgreSQL 18 and SQL Server 2022 images sequentially and accepts the SQL Server test image license. It needs no installed database clients or external connection strings.

```bash
python3 scripts/test_release_installation.py
python3 scripts/test_release_histories.py
python3 -m scripts.product_release.installation "$work/hosts" --revision "$revision" --digest "$digest"
```

The command verifies the package against the retained build values before executing the published Migrator directly on the worker. It uses a fresh container, a random password and a loopback-only port for each engine. The local Docker administrator can inspect transient credentials. Never share the daemon with other tenants. The disposable PostgreSQL connection disables TLS and the SQL Server connection trusts the container certificate. Do not use these settings on a deployment network.

For each engine it creates two empty databases and runs the production-mode upgrade with development role provisioning disabled. Native clients verify independent schema placement, populated migration histories and empty identity, registration, bootstrap, audit and session tables. A partial installation, unexpected data or a failed query stops the rehearsal. Cleanup removes the created container and its anonymous volumes on exit. Discard the worker after any interrupted run. These exercises use only disposable databases and synthetic grants.

## Verify repeat installation

Keep the verified source commit available in local Git. The [history verifier](../../scripts/product_release/histories.py) obtains provider-specific migration IDs from its paired source and designer files, and the EF version from the verified Migrator dependency manifest. Both complete, ordered histories must match those values after each invocation.

After the first successful installation the exercise writes a distinct synthetic marker to a separate table in each disposable database. It then repeats the same command on the same stores. Both individual markers and the inventories of user tables must survive unchanged. All original empty-state and schema isolation checks run again. Failure of either command ends the exercise. Production migrations remain a single controlled release job.

## Upgrade an earlier schema

Use a checkout containing the [pre-delivery revision](https://github.com/mosesparadise/OpenIdentityAdmin/commit/dddc8abbbd481b775a443b63cfb799e89c5be328). The [upgrade rehearsal](../../scripts/product_release/predecessor.py) builds only the earlier Migrator from that fixed Git snapshot using locked restore. Its output lives in private temporary storage outside the candidate. Both product stores predate audit delivery and the platform store also predates configuration findings.

```bash
python3 scripts/test_release_upgrade.py
python3 -m scripts.product_release.predecessor "$work/hosts" --revision "$revision" --digest "$digest"
```

The earlier Migrator creates the two historical schemas in a new disposable engine for each provider. The rehearsal requires 40 platform and six session migrations in the earlier revision and a strict matching prefix in the current revision. It inserts one synthetic revoked row per store with no usable credential, payload or reference. Only then does the current published Migrator run against those same stores. The original subjects, IDs, classifications and revocations must survive unchanged. The only expected new tables are audit dispatch in both stores and configuration issue and job records in the platform store.

This is a recorded prior schema exercise. Keep the independent frozen producer and supported-manager compatibility tests. Add the previous shipped version to upgrade evidence when a release exists. Do not downgrade a live schema or edit migration history to reproduce the exercise.

## Check runtime database privileges

The installation exercise creates four distinct, disposable database logins after the second successful upgrade. The owner issues explicit grants, keeping development provisioning disabled on the published installer. Use the [native probes](../../scripts/product_release/privileges.py) and run the controls with `python3 scripts/test_release_privileges.py`.

| Login | Store | Write probe | Additional reads |
| --- | --- | --- | --- |
| release_issuer | platform | Nonredeemable token | Applications, subject reservations |
| release_api | platform | Synthetic application and insert-only subject reservation | Subject reservations |
| release_worker | platform | Configuration issue | Applications, subject reservations |
| release_bff | adminsessions | Nonredeemable client state | None |

Each login reads its own exact migration history. Write probes read back their changes and roll back. Independent owner checks confirm cleanup. The exercise rejects schema creation, history inserts, updates and deletes, reservation updates and deletes, deletion of application registrations by the issuer or worker, and reads of protected records across stores. PostgreSQL checks object access in the other database, where connection alone can be permitted. SQL Server checks a qualified read from the authenticated connection. Only specific permission errors qualify. Incorrect credentials, syntax errors and outages fail the exercise.

These grants cover the listed probes on the packaged schema. Keep them separate from the deployment access policy. Additional operations on enabled services require a reviewed permissions inventory and real functional evidence under the deployed accounts. Never pass the installer credential to a web host.

## Rehearse one-time bootstrap

The installation exercise uses separate disposable platform logins for account creation and client registration. Both receive history reads, governance coordination and audit inserts. Each is denied schema creation, history writes, protected session reads and updates to the other command’s primary records. Neither command receives the installer credential or a session connection. The [two commands](../../scripts/product_release/bootstrap.py) use private redirected input in Production mode. Each also receives a real terminal without input and must refuse it. The exercise requires Linux PTYs and OpenSSL. Run `python3 scripts/test_release_bootstrap.py` for its failure controls.

- The [administrator initializer](../008-administrator-foundation/contracts/bootstrap.md) receives a fresh operation ID and randomly generated synthetic password. The disabled account must have pending enrollment, the expected role, a consumed receipt and one correlated audit entry. A repeat with the same identity and a different password must report prior initialization without changing stored state. A conflicting operation or username must fail.
- The [first-party registration](../../docs/operations/administrator-protocol-initialization.md) receives only a generated RSA public key and an HTTPS callback. The protected initializer must create one linked application, scope, profile and audit entry. Matching replay leaves all records unchanged. A changed callback fails. The private key is disposable and never sent to the installer.

Both exercises check fixed output on the expected stream and compare row digests in memory. No password, signing key, credential hash or input document belongs in evidence. There is no enrolled factor, issued session or live client here. Use the separate operator procedures and durable secret custody for an authorized environment.

## Replace a running generation

The [replacement exercise](../../scripts/product_release/replacement.py) runs the verified framework-dependent files in Production mode on a private Linux worker. It uses the four restricted logins from the installation exercise. The worker also gets read access to its empty application and subject grant queues, catalogue deletion and account deletion jobs, and read and delete access for cooldown, registration and expired session cleanup. No live jobs, delivery or endpoint activation are configured.

1. Start the first process for the role and check liveness and readiness before adding its replacement. Use ephemeral loopback ports. A correctly formed 503 during startup keeps the instance out of service. It must become ready within the original 60-second budget. After admission every check is a single observation. Require a distinct live PID and listener for each generation through Linux procfs. Check both during overlap.
2. Only after both return healthy responses, retire the predecessor with SIGTERM. A nonzero exit or forced termination fails verification. Confirm the replacement still responds. Keep the four replacements alive together.
3. In the owned disposable engine only, suspend new PostgreSQL database connections or take both SQL Server databases offline. Verify the engine state independently. A live process must answer `/alive` with 200 on both sides of a 503 `/health` response. A timeout or failed connection cannot count as negative readiness.
4. Restore both databases even after a probe error. Check each store directly, then check the same PIDs and listeners for successful liveness and readiness. Recheck migration histories, table inventories, continuity markers, all initialized administrator and registration records and the absence of sessions and tokens. Dispose every service and database.

Run `python3 scripts/test_release_replacement.py` for the controls and the installation command for both real engines. The rehearsal demonstrates process overlap and storage-dependent readiness on one worker. Load balancer behavior, service during customer traffic, active queue processing and cross-version compatibility require additional evidence.

## Rehearse issuer key changes

The [rollover exercise](../../scripts/product_release/rollover.py) runs in the installation check with each provider’s restricted issuer login. It requires Linux, OpenSSL 3 and private temporary space. Run `python3 scripts/test_release_rollover.py` for negative controls. Never provide real credentials. The exercise creates six independent RSA credentials using encrypted temporary material. Passwords reach OpenSSL over pipes and the issuer through its private process environment.

Each successful Production start must be ready with discovery and administrator login closed. A new private report must match the issuer, observation time, exact role assignments and independently derived certificate and public key fingerprints. Start with three active keys, stage the next signing and encryption pair, then activate all three replacements with the original three retained. Remove only the two previous token credentials. Copy the entire nonempty ring into separate private storage. Omitting the previous wrapping credential must cause the specific startup denial without a report or ring change. Restore access to that credential and require a successful cold start with the same ring. Temporary credentials, reports and rings are discarded.

This checks the loaded inventory with no issuance. The [issuer runbook](../../docs/operations/issuer-protection.md) and [live lifecycle tests](../006-issuer-lifecycle/contracts/key-lifecycle.md) govern live rollover. Require relying-party acknowledgement, complete old-process shutdown, expiry and retention windows including rollback allowances before actual retirement. Keep wrappers needed by historical keys and backups independently of token retirement.

## Back up and restore PostgreSQL

The [PostgreSQL drill](../../scripts/product_release/postgres_restore.py) runs at the end of installation with every packaged process stopped. Keep writers stopped across the two independent dumps. The exercise creates private custom archives inside the disposable container using `pg_dump -Fc`. It requires nonempty mode 0600 files inside a 0700 directory. It never loads an outside archive. Each target starts from `template0` with connections disabled. Public privileges are removed before opening the target to the owner. All six application and bootstrap logins must lack connect rights before and after `pg_restore`. Restore runs in a single transaction per database, excluding owner and ACL restoration.

The [continuity check](../../scripts/product_release/recovery.py) changes a synthetic marker in each original after both dumps. Recovered stores must retain the earlier markers while the originals keep the later ones. Compare the full schema table inventories, ordered migration histories, bootstrap and audit row digests and nonredeemable revoked token records. The two copies stay isolated until container disposal. Archives are removed even on failure. Run `python3 scripts/test_release_postgres_restore.py` for failure controls.

Separate databases on the same private instance exercise native logical restoration. Production recovery also requires independent infrastructure, protected off-host backups, role provisioning and evidence for the actual workload. Sequential dumps require a quiescent system or a separately proven consistency strategy.

## Back up and restore SQL Server

The [SQL Server drill](../../scripts/product_release/sqlserver_restore.py) uses the same quiescent installation and continuity checks. It runs with the disposable SQL Server 2022 Developer instance and its local tools. Inside a private directory, create two full copy-only backups with checksums. Restrict backup files to the SQL Server identity and verify the source, type, copy-only status, integrity flags and device path in the server backup history. The rehearsal uses fixed database names and the image’s standard data and log layout.

Require absent targets and unused paths. Run `RESTORE VERIFYONLY` with checksums on both archives before creating either target. Restore with checksums and explicit moves to independent files. Keep each database online in restricted-user mode through disposal. Check the physical layout, run `DBCC CHECKDB` and verify that no restored user has database owner role membership apart from the owner. The operator session tests all six login contexts against their assigned source and both isolated copies. Run `python3 scripts/test_release_sqlserver_restore.py` for the failure controls.

For a login with a user in the copied database, require error 923 for restricted access. Across stores require error 916 for the unmapped login. Both checks require successful access to the assigned original store, no elevated server roles and a negative access check on the copy.

SQL Server carries database users into the copies. Keep them isolated for reconciliation even if the restore succeeds. Only synthetic archives from this process are used. They are removed inside the container before disposal. Off-host encrypted backups, server-level provisioning, certificate custody and recovery of an entire installation require separate operational evidence.

## Time a recovery and challenge stale authority

Run the full installation procedure above and `python3 scripts/test_release_recovery.py`. The [timing check](../../scripts/product_release/recovery.py) reports three UTC observations, elapsed nanoseconds, source revision and package digest for each successful provider drill. Keep the build logs private. Compare the unrounded monotonic intervals with the [proposed objectives](../../docs/approved-v0.2/05-verification-operations.md#observability-and-recovery).

| Interval | Start | End | Maximum |
| --- | --- | --- | --- |
| Recovery point age | Before copying protected issuer files and taking either database backup | Simulated incident after both original stores record post-backup revocation | 900 seconds |
| Isolated recovery time | Simulated incident | After both restores, reconciliation, package and key checks, final source and target observations, isolation checks and archive removal | 3,600 seconds |

The [synthetic fixture](../../scripts/product_release/invalidation.py) keeps the administrator disabled. Each store has a previously revoked control and an additional authorization with a payload-free, unreferenced refresh token record. The issuer has session metadata for the disabled administrator. Its linked browser ticket contains a single invalid byte. There are no redeemable credentials. Use Unix seconds for issuer timestamps and UTC ticks for the ticket. Preserve the original absolute and idle deadlines.

1. Take backups with the fixture marked valid and unrevoked. Advance the source markers, invalidate the synthetic grants and sessions and verify both sources. Keep the originals intact as independent controls throughout recovery.
2. Restore both databases in isolation. Require the original markers and audit evidence and prove the post-backup revocations are missing. A copy taken after invalidation would miss this failure mode.
3. Invalidate only the known fixture rows. Each store records its own synthetic invalidation witness in the same transaction. Require the ticket creation identifiers and a single correlated revocation event. A failure in either store stops the exercise. Transactions are local to each database.
4. Recompute the package manifest against the original revision and trusted digest. Restore the encrypted credentials and complete issuer ring to new private locations. Rebuild the same issuer configuration using passwords retained separately in memory. Require unchanged file digests and a cold protection-only startup with the exact loaded key inventory. This dependency check uses the original restricted issuer login. No service receives a connection to either restored store.
5. Recheck both copies and originals, platform bootstrap and audit digests, session audit state, histories, markers, exact revocation times, prior revoked records and access restrictions. Dispose all copies. The fixture SQL is specific to this disposable exercise.

### Before an actual reopening

Keep issuance and browser access disabled. Record the incident window and identify independently trusted restore points, software version, configuration, external key references, retained issuer and BFF rings and every required historical decryptor. Reconcile both stores with independent revocation, audit and outbox evidence through the incident. Treat missing evidence as unsafe. Follow the [browser isolation and invalidation procedure](../../docs/operations/administrator-browser-sessions.md) and the [issuer key runbook](../../docs/operations/issuer-protection.md). Invalidate affected sessions, grants, browser generations, tickets, pending interactions and replayable protocol state. Address credential rotation and spent proofs before accepting new logins. Require reauthentication and current MFA. Validate old artifacts are refused and fresh authorized flows work before an authorized operator restores traffic.

These measurements cover small, stopped-writer fixtures in a surviving engine. Backup cadence, external custody, fleet deployment, BFF credential recovery, full service restoration, actual reauthentication, traffic recovery and production objectives still require operator evidence.
