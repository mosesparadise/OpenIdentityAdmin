# M09-B · Release packaging and production readiness

[Approval](../../docs/approval.md) · [PRD](../../docs/approved-v0.2/00-prd.md) · [Operations](../../docs/approved-v0.2/05-verification-operations.md) · [Roadmap](../../docs/roadmap.md)

1. A release engineer can publish the five product executables together from committed inputs, verify their contents, build non-root images and inspect the actual packaged assets. Reject contamination, partial builds, mismatched runtimes and changed files. Preserve both database providers, embedded browser assets and third-party notices. FR-16–18, NFR-01/02/08/11/14.
2. An operator can rehearse production settings without enabling development identities, forwarding untrusted request metadata, leaking credentials or treating liveness as proof of authority. Preserve the existing activation boundary and detect missing configuration. FR-11/18, NFR-01/08.
3. A release engineer can exercise fresh installation, repeat runs, upgrade, least privilege, protected bootstrap and recovery against disposable PostgreSQL and SQL Server. Keep migration credentials separate, test interruption and preserve audit and revocation safeguards. FR-05/12/15/17/18, NFR-02/06/08.
4. A reviewer can distinguish tested candidate behavior from deployment evidence. Require measured recovery intervals and state checks. Never infer production RPO, RTO, active fleet rotation, availability, human approval or certification from local tests.
