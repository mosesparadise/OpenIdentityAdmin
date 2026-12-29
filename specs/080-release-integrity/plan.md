# Delivery plan

[Requirements](spec.md) · [Ordered work](tasks.md) · [Verification](verification.md)

Extend the existing publication, dependency and offline evidence checks. Prefer standard machine-readable formats and established signing tools. Compare actual inputs at the release boundary and include independent negative controls. Keep original artifacts, deployment records and private keys outside the repository. Record operational procedures separately from executable checks. Use the approved release and security procedures for organizational decisions.

## Checklist and analysis

- [x] The four scenarios have acceptance criteria, negative cases and ordered work. Each task carries its section's requirements.
- [x] Reuse the verified package, container checks and existing two-provider workflow. Preserve the normal acceptance job and product verification scope.
- [x] Keep credentials and private evidence out of CI. Only fixtures and non-sensitive summaries belong in shared verification.
- [x] Preserve security policy, provider parity, API contracts and existing retention behavior. Record gaps for owners. No production mutations or external declarations.
- [x] Review, test, commit and squash each task separately. Verify the selected checks and compare the tested tree with main before starting another task.
