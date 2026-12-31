"""Candidate roll-up input and count controls, with synthetic identities only."""
import json
from pathlib import Path
import unittest
from unittest.mock import patch

import check_convergence as gate
from test_convergence_workflow import REVISION, TREE, RUN, snapshot

CONFIGURATION = 'c' * 64


def coverage():
    names = json.loads((gate.ROOT / 'eng/coverage-policy.json').read_text())['requiredModules']
    rows = []
    for name in names:
        empty = name.endswith(('.PostgreSql.Hosting', '.SqlServer.Hosting'))
        rows.append(dict(module=name, linesCovered=9, linesTotal=10, branchesCoveredLowerBound=0 if empty else 4,
                         branchesTotal=0 if empty else 5, zeroBranchPopulation=empty))
    return dict(commit=REVISION, tree=TREE, runId=str(RUN), runAttempt='1', modules=rows)


def record():
    return dict(schema=1, revision=REVISION, tree=TREE, configuration=CONFIGURATION, run=RUN,
                attempt=1, workflow=snapshot(), coverage=coverage(), mutationDigests=None, decisions={})


def check(data):
    return gate.evaluate(data, Path('.'), REVISION, TREE, CONFIGURATION, RUN, 1)


class ConvergenceTests(unittest.TestCase):
    def test_missing_authority_and_outcomes_stay_open(self):
        result = check(record())
        self.assertFalse(result['releaseApproved'])
        self.assertEqual(['decisions', 'mutations'], result['blockers'])
        self.assertIn('FR-01/PostgreSql', result['pendingOrFailed'])
        self.assertIn('FR-01/SqlServer', result['pendingOrFailed'])
        self.assertIn('FR-22', result['pendingOrFailed'])
        self.assertFalse(any(key.startswith('FR-20') for key in result['pendingOrFailed']))
        self.assertEqual(129, len(result['pendingOrFailed']))

    def test_aggregate_cannot_hide_one_missed_floor_or_empty_population(self):
        for changes in [dict(linesCovered=8), dict(branchesCoveredLowerBound=3),
                        dict(branchesCoveredLowerBound=0, branchesTotal=0, zeroBranchPopulation=True)]:
            data = record()
            row = data['coverage']['modules'][0]
            row.update(changes)
            self.assertEqual([row['module']], check(data)['coverageGaps'])
        data = record()
        missing = data['coverage']['modules'].pop()
        self.assertEqual([missing['module']], check(data)['coverageGaps'])

    def test_mixed_candidates_and_invalid_counts_fail(self):
        for field, value in [('attempt', True), ('configuration', 'd' * 64), ('tree', REVISION)]:
            with self.subTest(field=field), self.assertRaises(ValueError):
                check(dict(record(), **{field: value}))
        for changes in [dict(linesCovered=True), dict(linesTotal=0), dict(branchesTotal=-1),
                        dict(branchesCoveredLowerBound=6), dict(zeroBranchPopulation=0)]:
            data = record()
            data['coverage']['modules'][0].update(changes)
            with self.assertRaises(ValueError):
                check(data)
        data = record()
        data['coverage']['runAttempt'] = '2'
        with self.assertRaises(ValueError):
            check(data)

    def test_mutations_require_the_selected_attempt_and_exact_report_digests(self):
        data = record()
        jobs = {job['name']: job['id'] for job in data['workflow']['attempts'][0]['jobs']}
        records = data['mutationDigests'] = {}
        for folder, suite, provider in gate.inventory():
            job = jobs[gate.mutation_job(suite, provider)]
            records[folder] = dict(run=RUN, attempt=1, job=job, artifact=job + 500, archive='d' * 64, report='e' * 64)
        with patch.object(gate, 'reconcile', autospec=True) as call:
            self.assertNotIn('mutations', check(data)['blockers'])
            call.assert_called_once_with(Path('mutations'), gate.ROOT, REVISION, gate.manifest,
                                         pins=dict.fromkeys(records, 'e' * 64))
        records['PostgreSql']['attempt'] = 2
        with self.assertRaises(ValueError):
            check(data)

    def test_unknown_or_unattributed_decisions_cannot_clear(self):
        for name, changes in [('unknown', {}), ('wcag', dict(reviewer=None)), ('wcag', dict(evidence='0' * 64)),
                              ('wcag', dict(outcome='waived'))]:
            decision = dict(outcome='verified', reviewer='e' * 64, evidence='f' * 64)
            decision.update(changes)
            with self.assertRaises(ValueError):
                gate.review({name: decision})
