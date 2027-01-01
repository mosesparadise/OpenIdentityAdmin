# Reproduce release convergence checks

[Scope](spec.md) · [Tasks](tasks.md) · [Results](verification.md) · [Prior handoff](../080-release-integrity/handoff.md)

Use a clean trusted checkout of the candidate and the pinned Linux toolchain. Keep private evidence outside the checkout. Use synthetic data in shared checks.

## Requirements

Read the [matrix](requirements.md) with the [approved PRD](../../docs/approved-v0.2/00-prd.md). Run the following from the checkout root.

```sh
python3 scripts/test_convergence_requirements.py
python3 -m scripts.convergence.requirements
```

The [checker](../../scripts/convergence/requirements.py) compares the reviewed PRD digest, all 39 requirement IDs, the roadmap allocation and the minimum scopes. It resolves the referenced local records and emits each full criterion with its review prompts and lead role. Review a PRD change against [explicit approval](../../docs/approval.md) before replacing the expected digest. Do not update the digest simply to make the check pass.

Thirty-eight rows require R1 evidence. Twenty-three require both databases plus browser review, 13 require both databases and two have shared engineering controls. Keep FR-20 for the later release. The checker reports zero observations even when every link resolves. Review source relevance, changed behavior and missing cases separately. A linked plan or past run cannot establish acceptance of the current build.

Lead roles are engineering (ENG), identity (AUTH), management services (API), data (DATA), operations (OPS), security (SEC) and user experience (UX). Record the named individual for each role privately per candidate. An unassigned role remains open. Independent evidence and release authority remain with the designated owners.

## Provider-sensitive scenarios

Inspect [the provider selections](providers.md), then run these commands from the root.

```sh
python3 scripts/test_convergence_providers.py
python3 -m scripts.convergence.providers
```

The [provider checker](../../scripts/convergence/providers.py) reads the reviewed inventories independently of test execution. In the initial review 1,602 administrator and 58 persistence pairs matched. The SQL-only classification cases are listed separately. The 42 links select 56 distinct pairs for 21 requirements. Look up the full PostgreSQL name in `pairs` for its SQL Server counterpart. `unmapped_pairs` lists the other 1,604 pairs, and `unmapped_requirements` lists 15 provider-sensitive requirements awaiting other evidence. This count describes the sample. Expand it as review decisions mature.

Compare both names against the real provider reports from the same build, inspect the asserted effects and retain each failing or absent case. Review SQL guard changes against source and native metadata before refreshing the digest of the sorted, compact JSON name-to-metadata map. A new provider-specific class requires its own rationale. Never normalize other arguments to manufacture a match.

## Browser journeys

Read [current and deferred journeys](browsers.md), then run the [checker](../../scripts/convergence/browsers.py).

```sh
python3 scripts/test_convergence_browsers.py
python3 -m scripts.convergence.browsers
```

Match each active label to the corresponding report. The 56 active partitions require 518 planned executions. The declared total excludes missing profiles. See `release_gaps` for the unresolved Firefox sample. A-009 defers 255 more across 25 Firefox partitions and two partially deferred WebKit partitions. The report derives Firefox labels for comparison only. Only administrator rows have static case lists. Obtain the other complete identities at native discovery. A null provider marks a shared contract partition. A null case list means dynamic discovery is still needed.

## Management operations

Review [the comparison table](operations.md). After the normal locked build and contract tooling preparation, run `python3 scripts/verify_contracts.py core`. This clears the two enabled surface exports before discovery results are executed. Core generates both documents through test hosts and runs [operation checks](../../scripts/test_convergence_operations.mjs), then performs ordinary exports, generator validation, compatibility and supply-chain checks. Keep synthetic fixtures and default empty inventories separate. Review changed routes against both [management registration](../../src/backend/IdentityPlatform.Admin.Api/Features/Applications/Setup.cs) and [the browser proxy](../../src/backend/IdentityPlatform.Admin.Bff/Features/Applications/Setup.cs) before updating the table. A metadata match is only one part of the protected viewer and authorization review.

## Protocol and account journeys

Use [the decision pairs and native method index](protocol.md). Locate each method in its source class and list all native theory variants. For administrator methods match the full display names, signature and traits in the [provider report](providers.md). For issuer methods keep the HTTP partition separate from the 30 browser identities and resolve the actual inline and member data. Compare both provider reports, the exact browser partition where applicable, denied side effects and the intended success. A class name or a count alone cannot close the row.

## Service verification

Follow the [service map](services.md) for the selected profile and both databases. Separate process startup, healthy service, dependency loss, recovery and stop. Link the exact case results and restricted runtime observations before accepting each claim.

## Coverage scope

Run `python3 scripts/test_coverage_gate.py` in the checkout. Reconcile [project boundaries and exclusions](coverage.md) before accepting any per-module observations.

## Critical decisions

Follow the [mutation index](mutations.md) to the exact suite and provider. Check all three execution phases and review retained failures separately. Use only disposable builds for mutation testing.

## Mutation outcomes

Run `python3 scripts/test_mutations.py` for fixtures. Prepare the [private report set](mutations.md#reconcile-outcomes) for the exact checkout, then run `python3 scripts/mutation_outcomes.py "$PRIVATE_REPORT_DIRECTORY" "$(git rev-parse HEAD)"`. Any failure keeps evidence open. Retain earlier attempts and review survivor dispositions and provenance separately.

## Intermittent results

Use the [focused reproduction commands](intermittent.md#focused-reproduction) and retain each attempt. A subsequent green check cannot erase a failure.

## Candidate identity

Collect the [workflow projection](workflow.md#private-json-projection) and retest the exact main commit. Run `python3 scripts/test_convergence_requirements.py` for the combined requirement and workflow controls.

## Coverage observations

Run `python3 scripts/test_coverage_bounds.py` and `python3 scripts/test_coverage_identity.py`. Repeat the [independent count check](observations.md#independent-check) on the exact candidate's full coverage job and authenticated reports.

## Product review

Use the [journey register](human.md) and its separate observer worksheets for the reviewed build. Retain failures, unavailable environments, manual outcomes and reviewer decisions separately.

## Operations

Review the [deployment and capacity evidence](operations-review.md). Run `python3 -m scripts.capacity.preflight --managed-tokens 10000 --machine-tokens 0 --managed-authorizations 0` for the modeled historical population. The [revised bounds](../082-issuer-capacity/bounds.md) give exit 0 for this example, which requires measurement. Exit 1 still blocks insufficient headroom. Use measured occupancy and approved deployment evidence for a real review.

## Findings and authority

Run `python3 scripts/check_assurance.py` and `python3 -m scripts.assurance.reviews`. Compare the [decision register](decisions.md) with the current restricted assessment, incident, deployment and distribution records. Confirm the current date against the fixture exception before using the historical producer.

## Combined assessment

Use the [private input guide](combined.md) and `python3 scripts/check_convergence.py --inventory` to allocate review work. Keep the original evidence separate. Run `python3 scripts/test_convergence_requirements.py` to check the selection and failure controls.

## Rehearsal

Run `python3 scripts/test_convergence_rehearsal.py` for the [controlled failure and recovery exercise](rehearsal.md). Keep actual release records outside that fixture.
