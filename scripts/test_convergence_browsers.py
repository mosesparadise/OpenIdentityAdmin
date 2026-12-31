"""Protect the distinction between internal browser selection and outstanding evidence."""
from copy import deepcopy
import json
import subprocess
import sys
import unittest
from unittest.mock import patch

from control_runner import run
from convergence import browsers as review


class BrowserReviewTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.root = review.providers.requirements.register.ROOT
        cls.matrix = json.loads((cls.root / 'eng/test-matrix.json').read_bytes())
        cls.contracts = json.loads((cls.root / 'eng/contract-test-matrix.json').read_bytes())
        cls.cells = review.plan.select()
        cls.snapshot = review.report()

    def test_profile_distinguishes_all_current_and_deferred_work(self):
        result = self.snapshot
        self.assertEqual({'required_now': 518, 'deferred': 255, 'declared_total': 773}, result['counts'])
        self.assertEqual(0, result['observations'])
        self.assertFalse(result['release_approval'])
        self.assertEqual('no_declared_group', result['release_gaps']['sample_firefox'])
        rows = result['journeys']
        self.assertEqual(81, len(rows))
        self.assertEqual(56, sum(row['required_now'] > 0 for row in rows))
        for row in rows:
            self.assertEqual(row['declared_total'], row['required_now'] + row['deferred'])
            if row['browser'] == 'firefox':
                self.assertEqual(0, row['required_now'])
                self.assertNotIn('apphost', row['label'])
            if row['provider'] is None:
                self.assertEqual('contracts-' + row['browser'], row['label'])
                self.assertEqual(7, row['declared_total'])

    def test_administrator_identities_are_exhaustive_for_each_engine_and_provider(self):
        raw = json.loads((self.root / 'eng/administrator-test-matrix.json').read_bytes())
        for provider in ('PostgreSql', 'SqlServer'):
            expected = {name for name in raw[provider] if '.Features.Browser.' in name}
            self.assertEqual(93, len(expected))
            for browser in ('chromium', 'webkit', 'firefox'):
                names = [name for row in self.snapshot['journeys'] if row['browser'] == browser and
                         row['provider'] == provider for name in row['cases'] or []]
                self.assertCountEqual(expected, names)

    def test_only_webkit_lacks_the_exact_certificate_case_on_each_provider(self):
        for provider in ('PostgreSql', 'SqlServer'):
            name = review.CERTIFICATE + '(provider: "' + provider + '")'
            cases = {'target': (name, provider, True), 'other': ('other', provider, True)}
            for engine in ('chromium', 'webkit'):
                required, excluded = review.deferrals.select_required(cases, engine, provider)
                rows = [r for r in self.snapshot['journeys'] if r['browser'] == engine and r['provider'] == provider]
                self.assertEqual([v[0] for v in excluded.values()], [c for row in rows for c in row['certificate_deferrals']])
                self.assertIn('other', required)
                self.assertEqual(int(engine == 'webkit'), sum(r['deferred'] for r in rows))

    def test_missing_cell_and_same_size_duplicate_rejected(self):
        rows = self.cells['include']
        for changed in (rows[1:], rows[:-1] + [rows[0]], [dict(rows[0], label='other'), *rows[1:]]):
            with self.assertRaises(ValueError):
                review.profile(self.matrix, self.contracts, {'include': changed})

    def test_missing_contract_engine_and_relabelled_deferrals_rejected(self):
        for changed in (dict(self.contracts, browsers=['chromium', 'webkit']), dict(self.contracts, browser=7.0)):
            with self.assertRaises(ValueError):
                review.profile(self.matrix, changed, self.cells)
        with patch.object(review.deferrals, 'CERTIFICATE_METHOD', 'Other'), self.assertRaises(ValueError):
            review.profile(self.matrix, self.contracts, self.cells)
        with patch.object(review.plan, 'CONTRACT_PARTITIONS', ('core', 'webkit')), self.assertRaises(ValueError):
            review.profile(self.matrix, self.contracts, self.cells)

    def test_missing_sample_group_or_coverage_report_rejected(self):
        for name in ('SampleChromium', 'SampleWebKit', 'LocalDemo'):
            matrix = deepcopy(self.matrix)
            del matrix['apphost_native_groups'][name]
            with self.assertRaises(ValueError):
                review.profile(matrix, self.contracts, self.cells)
        inputs = review.coverage.expected_inputs(self.root, self.cells)
        for label in ('SqlServer-apphost-samplewebkit', 'PostgreSql-apphost-localdemo', 'SqlServer-apphost-localdemo'):
            changed = [p for p in inputs if label not in p.name]
            with patch.object(review.coverage, 'expected_inputs', return_value=changed), self.assertRaises(ValueError):
                review.profile(self.matrix, self.contracts, self.cells)

    def test_local_demo_exercises_both_providers_in_chromium_only(self):
        rows = [row for row in self.snapshot['journeys'] if row['label'].endswith('-localdemo')]
        self.assertCountEqual([('PostgreSql', 'chromium', 3), ('SqlServer', 'chromium', 3)],
                              [(r['provider'], r['browser'], r['required_now']) for r in rows])

    def test_swapped_counts_and_unassigned_browser_protection_types_rejected(self):
        inventory = review.providers.native.load_inventory(self.root / 'eng/administrator-test-matrix.json')
        matrix = deepcopy(self.matrix)
        matrix['administrator_browser_stories'].update(Accounts=15, Security=6)
        with self.assertRaises(ValueError):
            review.administrator(matrix, inventory)
        matrix = deepcopy(self.matrix)
        matrix['browser_protection_groups']['Sessions']['classes'][0] = 'UnknownTests'
        with self.assertRaises(ValueError):
            review.administrator(matrix, inventory)

    def test_module_and_imported_report_agree(self):
        result = subprocess.run([sys.executable, '-m', 'scripts.convergence.browsers'], cwd=self.root,
                                capture_output=True, check=True, text=True, timeout=60)
        self.assertEqual(self.snapshot, json.loads(result.stdout))


if __name__ == '__main__':
    run(9)
