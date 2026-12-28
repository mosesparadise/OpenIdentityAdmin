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
