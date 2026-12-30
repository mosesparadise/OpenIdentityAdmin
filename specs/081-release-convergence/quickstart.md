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
