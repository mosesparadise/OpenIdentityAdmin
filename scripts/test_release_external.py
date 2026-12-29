"""Exercise both rehearsal image identities and private, synthetic deployment records."""
from contextlib import redirect_stderr, redirect_stdout
import hashlib
from io import StringIO
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

import check_deployment as checker
from control_runner import run
from product_release import external

REVISION, RELEASE = 'a'*40, 'b'*64


def save(path, data):
    path.touch(mode=0o600)
    path.write_bytes(data)
    return hashlib.sha256(data).hexdigest()


class DeploymentTests(unittest.TestCase):
    def setUp(self):
        self.folder = Path(self.enterContext(TemporaryDirectory()))
        self.profile = self.folder / 'deployment.json'
        self.base = dict(revision=REVISION, release=RELEASE, provider='PostgreSql', configuration='c'*64)
        self.components = dict.fromkeys(external.ROLES)

    def record(self, name, **changes):
        product = self.base['provider'].lower() if name in ('platform', 'adminsessions') else 'synthetic-vendor'
        source = save(self.folder / (name + '.source'), b'synthetic record')
        version = {'postgresql': '18.1+build.1', 'sqlserver': '16.0.1000.6'}.get(product, '1.0')
        record = dict(self.base, component=name, product=product, version=version, state='present', source=source)
        record.update(changes)
        self.components[name] = save(self.folder / (name + '.evidence'), json.dumps(record).encode())

    def args(self):
        data = json.dumps(dict(self.base, schema=1, components=self.components)).encode()
        return [self.profile, REVISION, RELEASE, save(self.profile, data)]

    def result(self, expected, args=None):
        output, errors = StringIO(), StringIO()
        with redirect_stdout(output), redirect_stderr(errors):
            self.assertEqual(expected, checker.main(args or self.args()))
        if expected == 1:
            self.assertEqual('', output.getvalue())
            self.assertEqual('Invalid or unavailable deployment evidence.\n', errors.getvalue())
            return
        self.assertEqual('', errors.getvalue())
        self.assertNotIn('synthetic-vendor', output.getvalue())
        return json.loads(output.getvalue())

    def test_Given_Revision_When_Indexed_Then_SeparateRehearsalPinsFromExternalComponents(self):
        result = external.inventory(external.publish.revision(), RELEASE)
        profiles = result['profiles']
        self.assertEqual({'PostgreSql', 'SqlServer'}, profiles.keys())
        for key, prefix in [('PostgreSql', 'docker.io/library/postgres:18'),
                            ('SqlServer', 'mcr.microsoft.com/mssql/server:2022-latest')]:
            self.assertEqual(['platform', 'adminsessions'], profiles[key]['stores'])
            self.assertTrue(profiles[key]['exerciseImage'].startswith(prefix + '@sha256:'))
        self.assertEqual(16, len(result['components']))
        self.assertTrue(all(i['status'] == 'missing' for i in result['components'].values()))

    def test_Given_CompleteEvidence_When_Checked_Then_AccountForEachProviderSeparately(self):
        for provider in ('PostgreSql', 'SqlServer'):
            self.base['provider'] = provider
            for name in external.REQUIRED:
                self.record(name)
            for name in external.CONDITIONAL:
                self.record(name, state='disabled', product=None, version=None)
            self.assertEqual({'provider': provider, 'blockers': [], 'present': 11, 'reviewFR07': True,
                              'manualReviewRequired': True, 'disabled': sorted(external.CONDITIONAL)}, self.result(0))
            self.record('recovery-mail')
            self.assertEqual(12, self.result(0)['present'])
            self.assertFalse(self.result(0)['reviewFR07'])

    def test_Given_PlaceholderOrWrongDatabaseVersion_When_Checked_Then_Reject(self):
        for value in ('n-a', 'unspecified', 'unknown', 'latest'):
            self.record('backup', version=value)
            self.result(1)
        self.record('backup')
        for provider, version in [('PostgreSql', '16.0.1000.6'), ('SqlServer', '18.1')]:
            self.base['provider'] = provider
            self.record('backup')
            self.record('adminsessions', version=version)
            self.result(1)

    def test_Given_UnresolvedDecisions_When_Checked_Then_ListOnlyFixedGaps(self):
        self.assertEqual(sorted(external.ROLES), self.result(2)['blockers'])
        self.record('platform')
        self.assertNotIn('platform', self.result(2)['blockers'])
        self.components['unreviewed'] = None
        self.result(1)

    def test_Given_SwappedOrStaleEvidence_When_Checked_Then_Reject(self):
        for change in (dict(product='sqlserver'), dict(component='adminsessions'), dict(provider='SqlServer'),
                       dict(configuration='e'*64), dict(revision='b'*40), dict(release='c'*64),
                       dict(state='disabled', product=None, version=None), dict(version='latest')):
            self.record('platform', **change)
            self.result(1)

    def test_Given_InvalidOptionalDecision_When_Checked_Then_Reject(self):
        self.record('external-oidc', state='disabled')
        self.result(1)
        self.record('external-oidc', state='unreviewed')
        self.result(1)
        self.record('external-oidc', state='disabled', product=None, version=None)
        self.assertEqual(['external-oidc'], self.result(2)['disabled'])
        (self.folder / 'external-oidc.source').unlink()
        self.result(1)

    def test_Given_ChangedTrustInputs_When_Checked_Then_Reject(self):
        for index, value in [(1, 'c'*40), (2, 'd'*64), (3, 'a'*64)]:
            args = self.args()
            args[index] = value
            self.result(1, args)

    def test_Given_ChangedSourceOrPermissions_When_Checked_Then_Reject(self):
        for suffix in ('source', 'evidence'):
            self.record('backup')
            path = self.folder / ('backup.' + suffix)
            path.write_bytes(b'changed')
            self.result(1)
            self.record('backup')
            path.chmod(0o644)
            self.result(1)
            path.unlink()
            self.result(1)

    def test_Given_DuplicateOrSecretField_When_Checked_Then_RejectWithoutEcho(self):
        self.result(2)
        valid = self.profile.read_bytes()
        for field in (b'"schema":1,', b'"secret":"example",'):
            digest = save(self.profile, b'{' + field + valid[1:])
            self.result(1, [self.profile, REVISION, RELEASE, digest])


if __name__ == '__main__':
    run(9)
