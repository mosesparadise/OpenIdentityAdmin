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
