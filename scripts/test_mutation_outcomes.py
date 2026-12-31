"""Check missing, substituted, skipped and surviving mutations against disposable reports."""
from copy import deepcopy
import hashlib
import json
from pathlib import Path
import tempfile
import unittest

import mutation_outcomes as gate
from verify_mutations import ROOT, manifest

REVISION = 'c' * 40


def fixture(suite, provider):
    items = manifest(ROOT, suite)
    names = [gate.identity(item, provider) for item in items]
    control = dict(tests=sorted(names), total=len(items), passed=len(items), skipped=0, failed=0, seconds=0.01)
    rows, hashes = [], {}
    for item, name in zip(items, names, strict=True):
        data = (ROOT / item['path']).read_bytes()
        hashes[item['path']] = hashlib.sha256(data).hexdigest()
        mutated = data.replace(item['before'].encode(), item['after'].encode(), 1)
        rows.append(dict(id=item['id'], mutant_sha256=hashlib.sha256(mutated).hexdigest(),
                         verdict='killed_by_demonstrated_bypass', total=1, passed=0, skipped=0,
                         failed=1, tests=[name], seconds=1))
    return dict(version=1, suite=suite, provider=provider, commit=REVISION, mutations=rows,
                source_sha256=hashes, baseline=control, restored=deepcopy(control), source_restored=True)


class OutcomeTests(unittest.TestCase):
    def test_critical_decisions_match_reviewed_native_traits(self):
        matrix = json.loads((ROOT / 'eng/administrator-test-matrix.json').read_text())
        selected = {}
        for _, suite, provider in gate.inventory():
            if suite in ('sample', 'issuer'):
                continue
            for item in manifest(ROOT, suite):
                name = gate.identity(item, provider)
                self.assertIn(name, matrix[provider])
                self.assertNotIn(name, selected)
                selected[name] = item['id']
        tagged = [(name, trait['value']) for name, row in matrix['metadata'].items()
                  for trait in row['traits'] if trait['key'] == 'CriticalDecision']
        # The pre-proof policy substitution case remains a direct test without a dedicated mutant.
        pending = 'IdentityPlatform.Administrator.Tests.Features.ManagedApplications.ManagedScopeBindingTests.' \
                  'Given_GenuineManagedForm_When_PersistedPolicyIsSubstituted_Then_PasswordProofCannotAdvance'
        self.assertEqual(144, len(selected))
        for provider in ('PostgreSql', 'SqlServer'):
            selected[f'{pending}(provider: "{provider}")'] = 'managed-policy-binding'
        self.assertCountEqual(list(selected.items()), tagged)

    def test_all_reviewed_reports_are_required(self):
        with tempfile.TemporaryDirectory() as tmp:
            directory = Path(tmp)
            for name, suite, provider in gate.inventory():
                folder = directory / name
                folder.mkdir(mode=0o700)
                report = folder / 'evidence.json'
                report.write_text(json.dumps(fixture(suite, provider)))
                report.chmod(0o600)
            self.assertEqual(163, gate.reconcile(directory, ROOT, REVISION, manifest))
            directory.chmod(0o755)
            with self.assertRaises(ValueError):
                gate.reconcile(directory, ROOT, REVISION, manifest)
            directory.chmod(0o700)
            report.write_text(report.read_text().replace('"version": 1', '"version": 1, "version": 1'))
            with self.assertRaises(ValueError):
                gate.reconcile(directory, ROOT, REVISION, manifest)
            report.unlink()
            folder.rmdir()
            with self.assertRaises(ValueError):
                gate.reconcile(directory, ROOT, REVISION, manifest)

    def test_different_arguments_cannot_trade_places(self):
        items = manifest(ROOT)
        report = fixture('issuer', 'PostgreSql')
        rows = {row['id']: row for row in report['mutations']}
        a, b = rows['account-eligibility'], rows['session-eligibility']
        self.assertIn('mutation: "disabled"', a['tests'][0])
        a['tests'], b['tests'] = b['tests'], a['tests']
        with self.assertRaisesRegex(ValueError, 'selected identities'):
            gate.validate(report, ROOT, REVISION, 'issuer', 'PostgreSql', items)

    def test_no_disposition_or_partial_control_can_replace_a_kill(self):
        items = manifest(ROOT, 'sample')
        original = fixture('sample', 'unit')
        for path, value in [
                (('commit',), 'b' * 40), (('provider',), 'SqlServer'), (('source_sha256',), {}),
                (('source_restored',), 1), (('baseline', 'skipped'), 1), (('restored', 'tests'), []),
                (('mutations',), original['mutations'][:-1]), (('mutations', 1), original['mutations'][0]),
                (('mutations', 0, 'verdict'), 'survived'), (('mutations', 0, 'disposition'), 'waived'),
                (('mutations', 0, 'failed'), True), (('mutations', 0, 'seconds'), float('inf')),
                (('mutations', 0, 'mutant_sha256'), '0' * 64)]:
            changed = deepcopy(original)
            target = changed
            for part in path[:-1]:
                target = target[part]
            target[path[-1]] = value
            with self.subTest(path=path), self.assertRaises(ValueError):
                gate.validate(changed, ROOT, REVISION, 'sample', 'unit', items)


if __name__ == '__main__':
    unittest.main()
