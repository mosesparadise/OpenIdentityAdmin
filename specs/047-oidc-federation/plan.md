# Federation plan

Use the pinned OpenIddict client and EF reference state on issuer account endpoints. Restrict network destinations to static metadata. Pin the signing key. Keep the client scheme and state keys separate from server authority. Use local Razor forms and the existing ordinary account transaction. Require a fresh password and app code for link changes. Store a digest of exact issuer and subject in native Identity logins. Recheck owner eligibility and consume a fresh app code under lock before issuing a session.

Reuse the existing provider schemas, deletion cleanup and session ledger. No management API or generated client changes. [Checklist](checklists/requirements.md)
