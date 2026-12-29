# Reviewing the evidence

Start at the repository root. Use Python 3 and the checked-in [assurance register](../../docs/assurance/README.md). Keep private reports, assessor details and deployment records outside this checkout.

```sh
python3 scripts/check_assurance.py
python3 scripts/test_assurance.py
python3 scripts/test_assurance_worklist.py
python3 -m scripts.assurance.worklist
```

The worklist follows the pinned catalogue order. Each control shows its declared applicability and result separately. `assigned` means that the delivery role has a named owner. `all_fields` means that implementation, method (automated or manual), record, date and scope references are present. Inspect `missing` for the remaining fields. These counts cannot establish execution, freshness, independent assessment or approval.

At the start of M09-D the register had 12 pilot rows with all reference fields present and 333 empty rows. All 345 decisions were pending, with seven roles awaiting assignment. Reconcile the worklist with [the register](../../docs/assurance/controls.csv) by control ID before assigning review.

## Review procedures

Run `python3 scripts/test_assurance_reviews.py` and `python3 -m scripts.assurance.reviews`. The inventory grows as T003–T013 close. Each completed task has a Markdown file in `docs/assurance/reviews` named for the task, with official section headings in catalogue order. Cross-reference the versioned ID against the [official wording](../../docs/assurance/asvs-5.0.0.csv) and the worklist for routing and unresolved decisions.

Read each bullet as the control ID, evidence label, check to perform and outstanding evidence. The label resolves to a source path and a candidate xUnit method or `manual`. Use `external` only when the check depends on facilities outside the available source, including features whose presence needs confirmation. Explain the scope evidence needed. A missing facility always needs a decision.

The checker validates the inventory, paths and simple xUnit declaration text. Files containing block comment markers, conditional compilation, verbatim strings or multiline raw strings require manual review. The checker cannot prove compilation, discovery, execution, relevance or effectiveness. Before relying on any regression, review its assertions, run it on the release candidate for the relevant providers and retain the job identity, outcome, environment and outstanding manual evidence.

## NIST authentication and federation references

Use the [V6 procedures](../../docs/assurance/reviews/T006.md) with the 2025 guidelines. The section links below point to the [NIST publication source](https://github.com/usnistgov/800-63-4/tree/4f2487bb81adecdc84ccaac6920bf0b500b379ae) as rendered for [SP 800-63B-4](https://pages.nist.gov/800-63-4/sp800-63b.html) and [SP 800-63C-4](https://pages.nist.gov/800-63-4/sp800-63c.html). Apply each standard's actual requirements separately.

| ASVS 5.0.0 | NIST reference | Candidate evidence and unresolved decisions |
| --- | --- | --- |
| V6.1–V6.2 | [B §3.1.1.2](https://pages.nist.gov/800-63-4/sp800-63b.html#passwordver) | The issuer configures a minimum of 16 and disables the four character-class requirements. Verify effective Unicode length, blocklist sources and owner-initiated changes across all paths. |
| V6.3 | [B §2.2.2](https://pages.nist.gov/800-63-4/sp800-63b.html#aal2req), [§3.2.2](https://pages.nist.gov/800-63-4/sp800-63b.html#throttle), [§3.2.5](https://pages.nist.gov/800-63-4/sp800-63b.html#verifimpers), [§3.2.8](https://pages.nist.gov/800-63-4/sp800-63b.html#intent) | Administrator login offers a passkey. Verify phishing resistance, intent, fallback strength and abuse controls. Offering a passkey alone cannot establish mandatory hardware-backed authentication across all routes under V6.3.3. |
| V6.4 | [B §4.1](https://pages.nist.gov/800-63-4/sp800-63b.html#binding), [§4.2](https://pages.nist.gov/800-63-4/sp800-63b.html#recovery), [§4.5](https://pages.nist.gov/800-63-4/sp800-63b.html#invalidation), [§4.6](https://pages.nist.gov/800-63-4/sp800-63b.html#notification) | Reconcile factor enrollment and replacement proof with lost-device recovery, credential invalidation and notification records. Check all enrolled-factor paths separately from ordinary email recovery. |
| V6.5–V6.7 | [B §3.1.2](https://pages.nist.gov/800-63-4/sp800-63b.html#lookupsecrets), [§3.1.3](https://pages.nist.gov/800-63-4/sp800-63b.html#out-of-band), [§3.1.4.2](https://pages.nist.gov/800-63-4/sp800-63b.html#single-factor-otp-verifiers), [§3.2.12](https://pages.nist.gov/800-63-4/sp800-63b.html#randomness) | Review one-time use and timing, actual secret generation, protected storage and device verification. Check accepted clock skew independently of the displayed code interval. |
| V6.8 | [C §3.4](https://pages.nist.gov/800-63-4/sp800-63c.html#federated-identifier), [§3.8.1](https://pages.nist.gov/800-63-4/sp800-63c.html#account-linking), [§3.13.2](https://pages.nist.gov/800-63-4/sp800-63c.html#signed-assertion) | Reconcile issuer and subject binding, signed assertion validation, link approval, provider trust and assurance fallback. |

The approved administrator target is AAL2-oriented. Determining actual AAL and FAL requires the complete configuration, identity proofing, trust relationships and independent assessment.

## Session lifetime comparison

Compare [V7](../../docs/assurance/reviews/T007.md) with the [approved lifetimes](../../docs/approved-v0.2/03-protocol-security.md), NIST SP 800-63B-4 [§2.2.3](https://pages.nist.gov/800-63-4/sp800-63b.html#aal2reauth), [§5.1](https://pages.nist.gov/800-63-4/sp800-63b.html#bindings) and [§5.2](https://pages.nist.gov/800-63-4/sp800-63b.html#sessionreauthn).

| Boundary | Observed in source | Verify at deployment |
| --- | --- | --- |
| Administrator issuer | [AdministratorPolicy](../../src/core/IdentityPlatform.Core/Features/Identity/Authentication/AdministratorPolicy.cs) sets idle to 30 minutes, absolute to eight hours and live sessions to eight. Both timeouts fall within the NIST AAL2 recommendations of one hour idle and 24 hours overall. | Review risk rationale, reauthentication, admission at capacity and time synchronization. |
| Ordinary issuer | [OrdinarySessionPolicy](../../src/persistence/IdentityPlatform.Infrastructure/Features/Users/OrdinarySessionPolicy.cs) specifies a 900-second lifetime and 30 random bytes per handle. | Review parallel session limits and activity semantics independently of administrator settings. |
| Admin BFF | [SessionHandle](../../src/backend/IdentityPlatform.Admin.Bff/Features/Sessions/SessionHandle.cs) generates 32 random bytes. Local logout can complete while issuer logout is pending. | Exercise timeout and termination in each store and verify the relying party requires renewed authentication when due. |

Review session listing and termination independently of grant revocation. The presence of a grant-management screen does not establish that users can inspect or terminate their active sessions.

## OAuth and OpenID Connect reference checks

Apply the [V10 procedures](../../docs/assurance/reviews/T010.md) separately to the admin BFF, managed web and public clients, machine clients, relying parties and server endpoints that implement each flow. Preserve the [approved protocol profile](../../docs/approved-v0.2/03-protocol-security.md). Treat these links as review references. Product test results and standards-based conformance runs have different scopes.

| ASVS 5.0.0 | Normative reference | Evidence to compare |
| --- | --- | --- |
| V10.1–V10.2 | [RFC 9700 §§2.1–2.3](https://www.rfc-editor.org/rfc/rfc9700.html#section-2.1), [§4.4](https://www.rfc-editor.org/rfc/rfc9700.html#section-4.4) | Browser credential isolation, callback ownership, state consumption, exact issuer identification and minimum requested privileges. |
| V10.3 | [RFC 9700 §§2.2.1 and 2.3](https://www.rfc-editor.org/rfc/rfc9700.html#section-2.2.1), [RFC 7662 §2](https://www.rfc-editor.org/rfc/rfc7662.html#section-2) | Reconcile the API audience, delegated scope, session and authenticated introspection with the calling resource server. Check sender binding separately. |
| V10.4.1–6 | [RFC 6749 §4.1](https://www.rfc-editor.org/rfc/rfc6749.html#section-4.1), [RFC 7636 §4](https://www.rfc-editor.org/rfc/rfc7636.html#section-4), [RFC 9700 §2](https://www.rfc-editor.org/rfc/rfc9700.html#section-2) | Exact redirects, single-use code, 60-second limit, S256 and verifier binding. Record refresh replay and absolute expiry by client class. |
| V10.4.7–16 | [RFC 7009 §2](https://www.rfc-editor.org/rfc/rfc7009.html#section-2), [RFC 9126 §§2–3](https://www.rfc-editor.org/rfc/rfc9126.html#section-2), [RFC 7523 §3](https://www.rfc-editor.org/rfc/rfc7523.html#section-3), [RFC 9700 §2.5](https://www.rfc-editor.org/rfc/rfc9700.html#section-2.5) | Review PAR authorization, requested scopes, authentication at each backchannel, assertion consumption, registration and revocation. |
| V10.5 | [OIDC Core §3.1.3.7](https://openid.net/specs/openid-connect-core-1_0.html#IDTokenValidation), [Discovery §4.3](https://openid.net/specs/openid-connect-discovery-1_0.html#ProviderConfigurationValidation), [Back-Channel Logout §2.6](https://openid.net/specs/openid-connect-backchannel-1_0.html#Validation) | Verify issuer, trusted metadata, audience, signature and nonce in the receiving client. Confirm whether a logout-token receiver exists. |
| V10.6 | [OIDC Core §3.1.2.1](https://openid.net/specs/openid-connect-core-1_0.html#AuthRequest), [RP-Initiated Logout §2](https://openid.net/specs/openid-connect-rpinitiated-1_0.html#RPLogout) | Review code response type separately from query response mode. Confirm logout intent, validated hints, destination and resulting session state. |
| V10.7 | [OIDC Core §3.1.2.4](https://openid.net/specs/openid-connect-core-1_0.html#Consent), [§11](https://openid.net/specs/openid-connect-core-1_0.html#OfflineAccess), [RFC 8628 §3](https://www.rfc-editor.org/rfc/rfc8628.html#section-3) | Compare client identification, scope disclosure, explicit consent, offline approval, withdrawal and device confirmation. |

**Profile decisions remain open.** The [R1 scope](../../docs/approved-v0.2/00-prd.md) excludes DPoP and mTLS. Bearer-token validation cannot establish V10.3.5 or V10.4.14. Evaluate mandatory PAR across all clients for V10.4.13 and evaluate shared-secret profiles separately for V10.4.16. Retain mandatory PKCE and administrator PAR under [A-001](../../docs/amendments/A-001-certification-sequencing.md). Escalate any required profile change for approval.

## Key and transport evidence

Use the [V11 and V12 procedures](../../docs/assurance/reviews/T011.md) alongside the [issuer protection runbook](../../docs/operations/issuer-protection.md) and [BFF session store](../../docs/operations/bff-session-store.md). Reconcile active and retained credential roles by approved identifier, purpose and custodian without exporting key material. Check issuance, rotation and decommission records outside the checkout.

The [loopback audit client](../../src/persistence/IdentityPlatform.Infrastructure/Features/AuditForwarding/ReceiptClient.cs) supplies a sender certificate, restricts trust to the exercise authority and pins the receiver. It sets revocation checking to `NoCheck` for this rehearsal. Keep production certificate status evidence separate. Inspect actual TLS negotiation and trust at the edge, between services and on [PostgreSQL](../../src/persistence/IdentityPlatform.Database.PostgreSql/Features/Connections/PostgreSqlConnectionPolicy.cs) and [SQL Server](../../src/persistence/IdentityPlatform.Database.SqlServer/Features/Connections/SqlServerConnectionPolicy.cs) connections. Never include connection strings or certificates in the review notes.

## Data handling

For [V13 and V14](../../docs/assurance/reviews/T012.md), compare [session cleanup](../../src/persistence/IdentityPlatform.Infrastructure/Features/Sessions/Browser/BrowserSessionCleanup.cs) with [audit retention planning](../../docs/operations/audit-retention.md). The cleanup path selects expired browser dependencies for bounded deletion. The retention report is a read-only estimate. Its default 365-day horizon cannot authorize deletion or establish compliance with a hold. Record actual scheduling, disposal, backup treatment and access restrictions per data class in the protected deployment record.

Review [protected document access](../../src/backend/IdentityPlatform.Admin.Bff/Features/Documentation/ProtectedDocumentEndpoint.cs) for both viewers and the contract bytes. Check monitoring separately. Confirm actual audience restrictions and caching at every reverse proxy.

## Component and event review

Use [V15–V17](../../docs/assurance/reviews/T013.md) with the [dependency policy](../../docs/engineering/supply-chain.md), [audit investigation](../../docs/operations/audit-investigation.md) and [delivery procedure](../../docs/operations/audit-delivery.md). Compare direct and transitive packages with the release inventory and the remediation schedule in force for that release. Check version provenance and risk classification independently of license approval.

Follow a synthetic event from source through projection, restricted storage, delivery and independent ingestion. Match timestamp, operation, result, actor and correlation fields across both journals. The [projection](../../src/persistence/IdentityPlatform.Infrastructure/Features/AuditDelivery/AuditProjection.cs) represents platform time from Unix seconds and session time with a zero offset. Clock synchronization and alert response still require operational evidence. Verify missing event classes and denied actions explicitly. A successfully delivered event cannot establish completeness.

Determine whether any deployed service or integration implements TURN, media handling or signaling. Refer each V17 control to its assigned reviewers with that inventory, even if the candidate includes no such endpoints.

## Reconcile the inventory and observed results

```sh
python3 scripts/test_assurance_traceability.py
python3 -m scripts.assurance.traceability
```

Start with [the reconciliation record](reconciliation.md). The static command requires all chapters and verifies the source convention, project membership and reviewed provider cases where available. Its `observations` field remains null. Look up each public method in `method_controls` to see which checks share a regression. The check uses the repository's single outer test class and file-scoped namespace convention. Resolve an ambiguous reference by reviewing the implementation and test declaration before changing a reference.

For an execution comparison, first authenticate private CI artifacts against a single reviewed revision, workflow run and attempt. Match each downloaded archive to its GitHub digest and approved job. Select the reports for the referenced tests. Copy just the original TRX files, with distinct filenames, to an empty restricted directory outside the checkout. Run `python3 -m scripts.assurance.traceability --trx "$PRIVATE_TRX_DIRECTORY"`. Keep the reports, download links and raw test parameters private. The reader accepts up to 256 ordinary UTF-8 MTP reports with at most 32 MiB per report and 256 MiB total.

The reader requires consistent passing rows, definitions and execution identifiers. It counts results by declared assembly, type and method, including repeated theory and browser runs. It compares the two reviewed native case inventories on both databases. Review job, browser and provider scope separately. The report cannot establish build provenance, full test discovery, an assessor's conclusion or evidence freshness. Use the normal acceptance workflow for each new candidate.

## Independent findings

Run `python3 scripts/test_assurance_findings.py` with the other local checks. Use the [private review procedure](private-review.md) to compare the assessor's declared findings and retests with a candidate. Keep the reports, identities and input files out of CI.

## Config OP

Run `python3 scripts/test_config_op.py` for the synthetic contract. Follow the [restricted runbook](../../docs/operations/config-op.md) only on an authorized, isolated runner with the pinned suite and two-way TLS trust configured.

Use the [candidate comparison](candidate.md) to prepare and reconcile versioned deployment records with the original protected Config OP responses. Run `python3 scripts/test_assurance_candidate.py` for offline verification.

For the [restricted submission inventory](submission.md), use `python3 -m scripts.assurance.submission --template`. The candidate test command above also exercises the private inventory and the separate Basic OP and Config OP gates.

## Handoff

Use the [rehearsal results and outstanding decisions](handoff.md) to assign work and separate engineering progress from independent assessment and external certification.
