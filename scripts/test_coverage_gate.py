"""Exercise the real coverage CLI with bounded synthetic reports."""
from copy import deepcopy
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from xml.etree.ElementTree import Element, SubElement, ElementTree, parse

from coverage_scope import check_migrations, check_policy, check_scope

ROOT = Path(__file__).resolve().parents[1]
POLICY = json.loads((ROOT / "eng/coverage-policy.json").read_text())


class CoverageScopeTests(unittest.TestCase):
    def test_tracked_projects_match_collector_and_floors(self):
        check_scope(ROOT, POLICY)

    def test_policy_drift_requires_review(self):
        modules = set(POLICY['requiredModules'])
        xml = parse(ROOT / 'eng/coverage.xml').getroot()
        for key, value in [('minimumLineCoverage', .8999), ('minimumBranchCoverage', .7999),
                           ('requiredModules', sorted(modules)[1:]), ('requiredModules', sorted(modules) * 2),
                           ('requiredModules', dict.fromkeys(modules)),
                           ('exclusions', {**POLICY['exclusions'], '**/src/**': 'new'})]:
            with self.subTest(key=key), self.assertRaises(ValueError):
                check_policy({**POLICY, key: value}, modules, xml)
        altered = deepcopy(xml)
        SubElement(altered.find('.//Sources/Exclude'), 'Source').text = '.*'
        with self.assertRaisesRegex(ValueError, 'collector filters'):
            check_policy(POLICY, modules, altered)

    def test_unreviewed_or_incomplete_migration_sources_fail(self):
        snapshots = ['m/Platform/PlatformDbContextModelSnapshot.cs', 'm/Sessions/AdminSessionDbContextModelSnapshot.cs']
        pairs = ['m/' + area + '/20261024000342_Schema' + suffix
                 for area in ('Platform', 'Sessions') for suffix in ('.cs', '.Designer.cs')]
        check_migrations(snapshots + pairs, 'm/')
        for incomplete in (snapshots, pairs, snapshots[1:] + pairs, snapshots + pairs[2:]):
            with self.assertRaises(ValueError):
                check_migrations(incomplete, 'm/')
        for path in ['Service.cs', '20261024000343_Schema.cs', '20261024000343_Schema.Designer.cs']:
            with self.subTest(path=path), self.assertRaises(ValueError):
                check_migrations(snapshots + pairs + ['m/Platform/' + path], 'm/')


class CoverageGateTests(unittest.TestCase):
    def run_gate(self, missing=False, line=None, branch=None, duplicate=None):
        root = Element("coverage")
        packages = SubElement(root, "packages")
        for index, name in enumerate(POLICY["requiredModules"]):
            if missing and index == 0:
                continue
            SubElement(packages, "package", {"name": name, "line-rate": str(line if index == 0 and line is not None else .9),
                                            "branch-rate": str(branch if index == 0 and branch is not None else .8)})
        if duplicate is not None:
            name = POLICY['requiredModules'][0] + duplicate
            SubElement(packages, "package", {"name": name, "line-rate": "1", "branch-rate": "1"})
        with tempfile.TemporaryDirectory() as temp:
            report = Path(temp) / "coverage.xml"
            ElementTree(root).write(report)
            return subprocess.run([sys.executable, str(ROOT / "scripts/check-coverage.py"), str(report)], capture_output=True, text=True, timeout=10)

    def test_every_module_at_exact_floors_passes(self):
        self.assertEqual(0, self.run_gate().returncode)

    def test_duplicate_module_cannot_replace_a_failing_result(self):
        for suffix in ('', '.dll'):
            with self.subTest(suffix=suffix):
                result = self.run_gate(line=.5, duplicate=suffix)
                self.assertEqual(1, result.returncode)
                self.assertIn('duplicate module', result.stdout)

    def test_rates_must_be_finite_fractions_without_rounding_up(self):
        for value in ('1.01', 'Infinity', 'NaN', '-0.01', 'invalid', '0._9'):
            with self.subTest(rate=value):
                result = self.run_gate(branch=value)
                self.assertEqual(1, result.returncode)
                self.assertIn('invalid coverage rate', result.stdout)
                self.assertNotIn('Traceback', result.stderr)
        self.assertEqual(1, self.run_gate(line='0.8999999999999999999999').returncode)
        self.assertEqual(1, self.run_gate(branch='0.7999999999999999999999').returncode)

    def test_invalid_document_fails_without_a_traceback(self):
        with tempfile.TemporaryDirectory() as temp:
            report = Path(temp) / "coverage.xml"
            for content in ('<coverage>', '<other />'):
                report.write_text(content)
                result = subprocess.run([sys.executable, str(ROOT / "scripts/check-coverage.py"), str(report)],
                                        capture_output=True, text=True, timeout=10)
                self.assertEqual(1, result.returncode)
                self.assertIn('invalid coverage document', result.stdout)
                self.assertNotIn('Traceback', result.stderr)

    def test_one_missing_module_fails(self):
        result = self.run_gate(missing=True)
        self.assertEqual(1, result.returncode)
        self.assertIn("no execution evidence", result.stdout)

    def test_each_floor_is_enforced_independently(self):
        self.assertEqual(1, self.run_gate(line=.8999, branch=1).returncode)
        self.assertEqual(1, self.run_gate(line=1, branch=.7999).returncode)


if __name__ == "__main__":
    unittest.main()
