"""Exercise real paired identities and controlled substitutions without inferring execution."""
from copy import deepcopy
import json
import subprocess
import sys
import unittest
from unittest.mock import patch

from control_runner import run
from convergence import providers as review


class ProviderTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.root = review.requirements.register.ROOT
        cls.project, file = next(iter(review.traceability.MATRICES.items()))
        cls.data = review.native.load_inventory(cls.root / 'eng' / file)
        cls.pairs, cls.specific, cls.methods = review.inventories(cls.root)
        cls.table = (cls.root / review.REVIEW).read_text()
        cls.expected = {row.id for row in review.requirements.matrix() if row.scope in ('Browser', 'Both')}

    def test_real_inventory_all_rows_accounted_and_no_pass_claim(self):
        result = review.report()
        self.assertEqual(self.pairs, result['pairs'])
        self.assertEqual(105, len(result['sql_guard_cases']))
        mapped = result['bindings']
        ids = {f'FR-{i:02}' for i in (*range(1, 15), 16, 17, 19)} | {'NFR-02', 'NFR-05', 'NFR-08', 'NFR-10'}
        self.assertEqual(ids, set(mapped))
        self.assertEqual(self.expected - ids, set(result['unmapped_requirements']))
        self.assertEqual(42, sum(map(len, mapped.values())))
        covered = {name for methods in mapped.values() for row in methods.values() for name in row['pairs']}
        self.assertEqual(set(self.pairs) - covered, set(result['unmapped_pairs']))
        self.assertEqual(56, len(covered))
        self.assertEqual(0, result['observations'])
        self.assertFalse(result['release_approval'])

    def test_each_named_provider_is_indispensable(self):
        for provider in review.native.PROVIDERS:
            changed = dict(self.data)
            changed[provider] = self.data[provider][1:]
            with self.assertRaisesRegex(ValueError, 'unpaired'):
                review.counterparts(self.project, changed)

    def test_wrong_argument_or_changed_additional_dimensions_are_not_equivalent(self):
        old = self.data['SqlServer'][0]
        for new in (old.replace('SqlServer', 'PostgreSql'), old.replace('provider:', 'name:'),
                    old.replace(')', ', variant: "SqlServer")')):
            data = deepcopy(self.data)
            data['SqlServer'][0] = new
            data['metadata'][new] = data['metadata'].pop(old)
            with self.assertRaisesRegex(ValueError, 'mismatched|unpaired'):
                review.counterparts(self.project, data)

    def test_matching_malformed_display_names_fail_before_pairing(self):
        data = deepcopy(self.data)
        pg, sql = next(iter(self.pairs.items()))
        for provider, old in zip(review.native.PROVIDERS, (pg, sql)):
            new = old + ' invalid'
            data[provider][data[provider].index(old)] = new
            data['metadata'][new] = data['metadata'].pop(old)
        with self.assertRaisesRegex(ValueError, 'mismatched'):
            review.counterparts(self.project, data)

    def test_different_native_method_signature_and_trait_rejected(self):
        for field, value in [('methodName', 'Another'), ('methodArity', False), ('traits', 'Browser')]:
            data = deepcopy(self.data)
            meta = data['metadata'][data['PostgreSql'][0]]
            if field == 'traits':
                meta[field].append({'key': 'Category', 'value': value})
            else:
                meta['type'][field] = value
            with self.assertRaisesRegex(ValueError, 'native method|signatures or traits'):
                review.counterparts(self.project, data)

    def test_guard_exceptions_are_exact_and_cannot_expand_or_disappear(self):
        for add in (True, False):
            changed = deepcopy(self.data)
            old = next(iter(self.specific))
            if add:
                extra = old + ' extra'
                changed['SqlServer'].append(extra)
                changed['metadata'][extra] = changed['metadata'][old]
            else:
                changed['SqlServer'].remove(old)
                del changed['metadata'][old]
            with patch.object(review.traceability, 'MATRICES', {self.project: 'test.json'}), \
                    patch.object(review.native, 'load_inventory', return_value=changed), \
                    self.assertRaisesRegex(ValueError, 'SQL guard'):
                review.inventories(self.root)

    def test_bindings_must_resolve_to_the_test_and_expected_pair_count(self):
        row = self.table.splitlines()[-1]
        empty = self.table.partition('\n| FR-01')[0]
        with self.assertRaisesRegex(ValueError, 'empty provider'):
            review.bindings(self.root, self.methods, self.expected, empty)
        for bad in (row + '\n' + row, row.replace('NFR-10', 'FR-20'), row.replace('NFR-10', 'FR-22'),
                    row.replace('../../', 'xx/yy/'), row.replace('Given_', 'Missing_'), row.replace('| 1 |', '| 3 |')):
            with self.assertRaises(ValueError):
                review.bindings(self.root, self.methods, self.expected, self.table.replace(row, bad))

    def test_matching_symbol_in_a_different_assembly_cannot_supply_cases(self):
        methods = self.methods.copy()
        correct = next(key for key in methods if '.AuditRetentionTests.' in key[1])
        wrong = next(project for project in review.traceability.MATRICES if project != correct[0])
        methods[wrong, correct[1]] = methods.pop(correct)
        with self.assertRaisesRegex(ValueError, 'reviewed provider cases changed'):
            review.bindings(self.root, methods, self.expected, self.table)

    def test_module_reports_complete_pairs_and_separate_guard_identities(self):
        result = subprocess.run([sys.executable, '-m', 'scripts.convergence.providers'], cwd=self.root,
                                capture_output=True, text=True, check=True, timeout=60)
        report = json.loads(result.stdout)
        self.assertEqual(self.pairs, report['pairs'])
        self.assertEqual(sorted(self.specific), report['sql_guard_cases'])
        self.assertTrue(all(a != b for a, b in self.pairs.items()))


if __name__ == '__main__':
    run(9)
