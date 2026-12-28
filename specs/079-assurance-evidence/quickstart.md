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
