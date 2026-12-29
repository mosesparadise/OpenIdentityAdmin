"""Exercise complete synthetic evidence folders and isolated cross-file substitutions."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import MagicMock, patch

from assurance import candidate, private, submission
import test_assurance_findings as assessment
import config_op as op
from control_runner import run
from test_assurance_receipts import COMMIT, INVOCATION, PROVIDERS, report, runs
import test_config_op as config


def save(folder, name, value):
    data = value if isinstance(value, bytes) else json.dumps(value).encode()
    path = folder / name
    path.touch(mode=0o600)
    path.write_bytes(data)
    return hashlib.sha256(data).hexdigest()


def fixture(folder, info=True):
    versions = dict(version='1.0.0', dotnet='10.0.11', openiddict='7.7.2')
    deployments = {}
    for provider in PROVIDERS:
        deployment = dict(provider=provider, revision=COMMIT, **versions, clients='e'*64, manifest='d'*64, tls='f'*64)
        deployments[provider] = save(folder, provider + '.deployment.json', deployment)
    profile = dict(schema=1, revision=COMMIT, **versions, clients='e'*64, pkce=['S256'], administratorPar=True,
                   responseType='code', responseMode='query', registration='static_client', deployments=deployments)
    configuration = save(folder, 'profile.json', profile)
    records = runs()
    for provider, record in records.items():
        suite = config.ConfigOpTests()
        suite.setUp()
        suite.info.update(testId=record['testId'], planId=record['planId'])
        logs = [dict(row, testId=record['testId'], _id=record['testId'] + row['_id'][4:])
                for row in suite.logs if info or row.get('result') != 'INFO']
        record.update(configuration=configuration, informational=int(info),
                      infoDigest=save(folder, provider + '.info.json', suite.info),
                      logDigest=save(folder, provider + '.log.json', logs))
        save(folder, provider + '.json', record)
    data = report(records)
    save(folder, 'discovery.trx', data)
    save(folder, 'receipt.json', op.receipts(folder, COMMIT, INVOCATION, data))
    for provider in PROVIDERS:
        (folder / (provider + '.json')).unlink()
    return configuration


class CandidateTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.folder = Path(directory.name)
        self.configuration = fixture(self.folder)

    def read(self, name):
        return private.read(self.folder / name)

    def invalid(self, configuration=None):
        with self.assertRaises(private.ERRORS):
            candidate.evaluate(self.folder, COMMIT, configuration or self.configuration)

    def cli(self, code):
        out = subprocess.run([sys.executable, '-m', 'scripts.assurance.candidate', str(self.folder),
                              COMMIT, self.configuration], cwd=op.ROOT, capture_output=True, text=True, timeout=10)
        self.assertEqual(code, out.returncode)
        self.assertNotIn(str(self.folder), out.stdout + out.stderr)
        self.assertNotIn(COMMIT, out.stdout + out.stderr)
        return out

    def test_Given_ConsistentFixture_When_Compared_Then_DistinguishInfoFromApproval(self):
        result = json.loads(self.cli(2).stdout)
        self.assertEqual({'review_informational': 2}, result['blockers'])
        self.assertEqual({'PostgreSql': 1, 'SqlServer': 1}, result['informational'])
        self.configuration = fixture(self.folder, info=False)
        result = json.loads(self.cli(0).stdout)
        self.assertTrue(result['manual_review_required'])
        self.assertFalse(result['release_approval'])

    def test_Given_MissingOrMalformedReport_When_Checked_Then_NoPrivateDiagnostic(self):
        save(self.folder, 'discovery.trx', b'<private-canary>')
        self.assertEqual('Invalid or unavailable private evidence.\n', self.cli(1).stderr)
        (self.folder / 'discovery.trx').unlink()
        self.assertEqual('', self.cli(1).stdout)

    def test_Given_WrongExternalAnchors_When_Compared_Then_Reject(self):
        self.invalid('0'*64)
        with self.assertRaises(ValueError):
            candidate.evaluate(self.folder, 'e'*40, self.configuration)

    def test_Given_WeakenedProfile_When_Repinned_Then_RejectBeforeReceipt(self):
        profile = self.read('profile.json')
        for key, value in [('schema', True), ('administratorPar', 1), ('pkce', ['S256', 'plain']),
                           ('responseType', 'token'), ('responseMode', 'form_post'), ('registration', 'dynamic')]:
            digest = save(self.folder, 'profile.json', {**profile, key: value})
            with self.assertRaises(ValueError):
                candidate.profile(self.folder, COMMIT, digest)

    def test_Given_DeploymentDrift_When_Repinned_Then_RejectEitherProvider(self):
        for provider in PROVIDERS:
            name = provider + '.deployment.json'
            row = self.read(name)
            for key, value in [('provider', 'wrong'), ('version', '2.0.0'), ('revision', 'e'*40), ('clients', '9'*64),
                               ('dotnet', '9.0.0'), ('openiddict', '6.0.1'), ('manifest', None), ('tls', 'absent')]:
                profile = self.read('profile.json')
                profile['deployments'][provider] = save(self.folder, name, {**row, key: value})
                digest = save(self.folder, 'profile.json', profile)
                with self.assertRaises(ValueError):
                    candidate.profile(self.folder, COMMIT, digest)
            fixture(self.folder)

    def test_Given_ChangedSuiteOrReport_When_Reconciled_Then_Reject(self):
        original = self.read('receipt.json')
        for key in ('schema', 'commit', 'invocation', 'suite', 'reviewedSource', 'image', 'plan', 'module',
                    'variant', 'native', 'runs'):
            save(self.folder, 'receipt.json', {**original, key: 'wrong'})
            self.invalid()

    def test_Given_UnrelatedReport_When_ClaimingMatchingVersions_Then_Reject(self):
        data = (self.folder / 'discovery.trx').read_bytes()
        evidence = self.read('receipt.json')
        for version, other in [(b'1.0.0 ', b'1.0.1 '), (b'7.7.2', b'7.7.1'), (b'10.0.11 ', b'9.0.12 ')]:
            for changed in (data.replace(version, b'fake'), data.replace(version, other, 1)):
                with self.assertRaises(ValueError):
                    op.executions(changed, evidence['runs'])
            changed = data.replace(version, other)
            save(self.folder, 'discovery.trx', changed)
            evidence['native'] = op.executions(changed, evidence['runs'])
            save(self.folder, 'receipt.json', evidence)
            self.invalid()

    def test_Given_PlanOrStatusSubstitution_When_Checked_Then_Reject(self):
        for provider in PROVIDERS:
            name = provider + '.info.json'
            info = self.read(name)
            for key, value in [('status', 'WAITING'), ('planId', 'other'), ('testId', 'other'), ('config', {}),
                               ('publish', 'summary'), ('result', 'WARNING'), ('version', '5.3.1')]:
                save(self.folder, name, {**info, key: value})
                log = provider + '.log.json'
                files = {key: (self.folder / key).read_bytes() for key in (name, log)}
                with self.assertRaises((ValueError, KeyError)):
                    candidate.plan(files, provider, self.read('receipt.json')['runs'][provider])
                self.invalid()
            save(self.folder, name, info)

    def test_Given_TiedTimes_When_Recording_Then_SaveOnlyTerminalInfoAndExactLogBytes(self):
        suite = config.ConfigOpTests()
        suite.setUp()
        name = 'PostgreSql'
        folder = self.folder / 'captured'
        folder.mkdir(mode=0o700)
        raw = [json.dumps(row, indent=1).encode() for row in
               (suite.plan, suite.test, dict(suite.info, status='WAITING', result='UNKNOWN'), suite.info, suite.logs)]
        replies = []
        for i, data in enumerate(raw):
            response = MagicMock(status=201 if i < 2 else 200)
            response.headers.get_content_type.return_value = 'application/json'
            response.read.return_value = data
            replies.append(response)
        env = {op.RUN_DIRECTORY: str(folder), op.CANDIDATE: COMMIT, op.INVOCATION: INVOCATION,
               op.CONFIGURATION: self.configuration}
        with patch.dict(os.environ, env, clear=True), patch.object(op, 'candidate', return_value=COMMIT), \
                patch.object(op, 'check_container'), patch.object(op.time, 'sleep'), \
                patch.object(op.http.client, 'HTTPSConnection') as connection:
            connection.return_value.getresponse.side_effect = replies
            op.record(name, suite.issuer)
        run_record = json.loads((folder / 'PostgreSql.json').read_bytes())
        for kind, data in [('info', raw[-2]), ('log', raw[-1])]:
            self.assertEqual(data, (folder / f'{name}.{kind}.json').read_bytes())
            self.assertEqual(hashlib.sha256(data).hexdigest(), run_record[kind + 'Digest'])

    def test_Given_AdditionalConfiguration_When_ComparingToCapturedBytes_Then_Reject(self):
        name = 'SqlServer.info.json'
        info = self.read(name)
        info['config']['extra'] = True
        save(self.folder, name, info)
        self.invalid()

    def test_Given_ChangedLog_When_ResultUnchanged_Then_Reject(self):
        records = self.read('PostgreSql.log.json')
        records[0]['msg'] = 'replaced'
        save(self.folder, 'PostgreSql.log.json', records)
        self.invalid()


class SubmissionTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.folder = Path(directory.name)
        self.configuration = fixture(self.folder)
        self.record = dict(submission.template(), revision=COMMIT, configuration=self.configuration)
        self.exports = {}
        receipt = private.read(self.folder / 'receipt.json')
        for provider in PROVIDERS:
            row = receipt['runs'][provider]
            digest = save(self.folder, provider + '.export', provider.encode())
            self.exports[provider] = dict(planId=row['planId'], testId=row['testId'], sha256=digest)

    def check(self):
        save(self.folder, 'submission.json', self.record)
        result = submission.evaluate(self.folder, COMMIT, self.configuration)
        self.assertEqual('A-001', result['blockers']['basic_op'])
        for key in ('submission_authorized', 'release_approval', 'certified', 'export_contents_verified',
                    'provider_attribution_verified'):
            self.assertFalse(result[key])
        return result

    def test_Given_AbsentPartialAndPairedExports_When_Inventoried_Then_KeepProfilesSeparate(self):
        empty = self.check()
        self.assertEqual('absent', empty['config']['state'])
        self.assertEqual(['listing', 'mark_authorization', 'submission_status'], empty['external_records_missing'])
        self.assertNotIn('listing', empty['blockers']['missing_references'])
        self.assertIn('client_deactivation', empty['blockers']['missing_references'])
        self.assertIn('credential_revocation', empty['blockers']['missing_references'])
        self.record['config'] = dict(self.exports, SqlServer=None)
        self.assertEqual('incomplete', self.check()['config']['state'])
        self.record['config'] = self.exports
        result = self.check()
        self.assertEqual('awaiting_review', result['config']['state'])
        self.assertEqual(2, result['blockers']['review_informational'])
        self.assertEqual(2, result['config']['exports'])

    def test_Given_BasicSuccessOrApprovalClaim_When_Declared_Then_Reject(self):
        for key, value in [('basic', self.exports), ('schema', True), ('approval', True),
                           ('configuration', '0'*64), ('revision', 'f'*40)]:
            with patch.dict(self.record, {key: value}), self.assertRaises(ValueError):
                self.check()

    def test_Given_ExportSwapsOrTampering_When_Matched_Then_Reject(self):
        self.record['config'] = self.exports
        for field in ('planId', 'testId', 'sha256'):
            with patch.dict(self.exports['SqlServer'], {field: self.exports['PostgreSql'][field]}), \
                    self.assertRaises(ValueError):
                self.check()
        save(self.folder, 'SqlServer.export', b'replaced')
        with self.assertRaises(ValueError):
            self.check()

    def test_Given_ChangedSuiteLog_When_ExportsMatch_Then_Reject(self):
        self.record['config'] = self.exports
        save(self.folder, 'PostgreSql.log.json', b'[]')
        with self.assertRaises(ValueError):
            self.check()

    def test_Given_RelabelledContents_When_HashesAgree_Then_KeepAttributionOpen(self):
        self.record['config'] = self.exports
        for provider, other in zip(PROVIDERS, reversed(PROVIDERS)):
            self.exports[provider]['sha256'] = save(self.folder, provider + '.export', other.encode())
        self.assertEqual('awaiting_review', self.check()['config']['state'])

    def test_Given_DuplicateBytesOrUnsafeFile_When_Compared_Then_Reject(self):
        self.record['config'] = self.exports
        with patch.object(submission, 'MAX_EXPORT', 2), self.assertRaises(ValueError):
            self.check()
        path = self.folder / 'SqlServer.export'
        path.chmod(0o644)
        with self.assertRaises(ValueError):
            self.check()
        path.chmod(0o600)
        self.exports['SqlServer']['sha256'] = save(self.folder, path.name, b'PostgreSql')
        with self.assertRaises(ValueError):
            self.check()

    def test_Given_DanglingExportOrIncompleteBindings_When_Checked_Then_Reject(self):
        self.record['config'] = self.exports
        (self.folder / 'SqlServer.export').unlink()
        with self.assertRaises(FileNotFoundError):
            self.check()
        self.exports.pop('SqlServer')
        with self.assertRaises(ValueError):
            self.check()

    def test_Given_ReferencesForEverySlot_When_Recorded_Then_RequireManualDecision(self):
        self.record['config'] = self.exports
        reference = dict(owner='custodian', recorded=assessment.day(0), sha256='1'*64)
        self.record['support'] = dict.fromkeys(submission.SUPPORT, reference)
        result = self.check()
        self.assertNotIn('missing_references', result['blockers'])
        self.assertTrue(result['blockers']['independent_review_required'])
        for field, value in [('owner', ''), ('recorded', assessment.day(1)), ('sha256', None)]:
            with patch.dict(reference, {field: value}), self.assertRaises(ValueError):
                self.check()

    def test_Given_Findings_When_Compared_Then_KeepResidualRiskAndBlockers(self):
        record = assessment.fixture()
        record['configuration'] = record['original']['configuration'] = self.configuration
        self.record['findings'] = save(self.folder, 'findings.json', record)
        result = self.check()
        self.assertEqual({'high': 1}, result['residual'])
        self.assertEqual({'unresolved_serious_risk': 1}, result['blockers']['findings'])
        review = dict(owner='reviewer', recorded=assessment.day(-1), sha256='f'*64)
        self.record['support']['independent_assessment'] = review
        with self.assertRaises(ValueError):
            self.check()
        review['sha256'] = record['report']
        self.assertEqual(result['residual'], self.check()['residual'])
        self.record['findings'] = '0'*64
        with self.assertRaises(ValueError):
            self.check()

    def test_Given_PrivateInput_When_RunningCli_Then_ReturnOnlyAggregateBlockers(self):
        command = [sys.executable, '-m', 'scripts.assurance.submission']
        template = subprocess.run(command + ['--template'], cwd=op.ROOT, capture_output=True, timeout=10, check=True)
        self.assertEqual(submission.template(), json.loads(template.stdout))
        self.record['config'] = self.exports
        self.check()
        args = command + [str(self.folder), COMMIT, self.configuration]
        result = subprocess.run(args, cwd=op.ROOT, capture_output=True, text=True, timeout=10)
        self.assertEqual(2, result.returncode)
        self.assertEqual('', result.stderr)
        self.assertEqual('blocked', json.loads(result.stdout)['basic'])
        for value in (COMMIT, self.configuration, str(self.folder), 'test0', 'plan0'):
            self.assertNotIn(value, result.stdout)
        save(self.folder, 'submission.json', b'private-canary')
        failed = subprocess.run(args, cwd=op.ROOT, capture_output=True, text=True, timeout=10)
        self.assertEqual(1, failed.returncode)
        self.assertEqual('', failed.stdout)
        self.assertEqual('Invalid or unavailable private evidence.\n', failed.stderr)


if __name__ == '__main__':
    run(21)
