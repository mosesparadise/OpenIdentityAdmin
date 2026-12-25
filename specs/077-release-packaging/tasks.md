# M09-B · [Specification](spec.md) · [Plan](plan.md) · [Verification](verification.md)

## Product build · FR-16–18, NFR-01/02/08/14

- [x] T001 Publish the five Release hosts together from a clean locked source snapshot.
- [x] T002 Validate runtime, database provider, migration and production configuration contents.
- [x] T003 Check the actual embedded React, Razor support and documentation assets against source.
- [x] T004 Bind the complete file inventory to the source revision and verify copies against a trusted digest.
- [x] T005 Build separate non-root runtime images from verified outputs and a pinned base.
- [x] T006 Inspect built images for entry point, user, provenance and payload drift.

## Runtime boundaries · FR-11/16/18, NFR-01/08

- [x] T007 Enforce a restricted container execution profile and private writable mounts.
- [x] T008 Reject unsafe production host overrides and development-only activation.
- [x] T009 Exercise published service startup, health and dormant route isolation.
- [x] T010 Verify the trusted reverse proxy boundary and reject spoofed forwarding metadata.

## Installation and recovery · FR-05/12/15/17/18, NFR-02/06/08/11

- [x] T011 Run isolated fresh installation with the published Migrator on each provider.
- [x] T012 Verify idempotence and migration history after repeat installation.
- [x] T013 Exercise upgrade from a prior schema with retained data.
- [x] T014 Verify runtime database privilege boundaries independently of the installer.
- [x] T015 Exercise protected bootstrap and reject repeat or unprotected use.
- [x] T016 Exercise rolling process replacement and readiness during interruption.
- [ ] T017 Check key rollover overlap, retirement and protected recovery dependencies.
- [ ] T018 Rehearse native PostgreSQL backup and isolated restore.
- [ ] T019 Rehearse native SQL Server backup and isolated restore.
- [ ] T020 Evaluate both restore drills for recovery timing, consistency and revocation safety.
