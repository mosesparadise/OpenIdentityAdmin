"""Synthetic independent-review evidence. No private assessment records are required in CI."""
import copy
from datetime import datetime, timedelta, timezone
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

from assurance import findings, private
from control_runner import run

REVISION, CONFIGURATION = 'a' * 40, 'b' * 64
TODAY = datetime.now(timezone.utc).date()


def day(offset):
    return (TODAY + timedelta(days=offset)).isoformat()


def fixture():
    return {
        'schema': 1, 'revision': REVISION, 'configuration': CONFIGURATION, 'report': 'c' * 64,
        'original': {'revision': REVISION, 'configuration': CONFIGURATION},
        'reviewed': day(-3), 'assessor': 'private-canary', 'contributors': ['owner-a', 'owner-b'],
        'roles': ['application-administrator', 'auditor'], 'scope': sorted(findings.SCOPE), 'count': 1,
        'findings': [{'id': 'issue-01', 'controls': ['v5.0.0-6.4.3'], 'severity': 'high',
                      'exploitability': 'yes', 'disposition': None, 'owner': 'owner-a',
                      'due': day(1), 'correction': None, 'retest': None}],
    }


def correction():
    return {'reference': 'fix-01', 'applied': day(-2)}


def retest(result='passed'):
    return {'revision': REVISION, 'configuration': CONFIGURATION, 'reviewer': 'assessor-b',
            'tested': day(-1), 'evidence': 'd' * 64, 'result': result}


class FindingsTests(unittest.TestCase):
    def checked(self, record):
        return findings.evaluate(record, REVISION, CONFIGURATION, TODAY)

    def invalid(self, record):
        with self.assertRaises((ValueError, TypeError)):
            self.checked(record)

    def test_Given_EmptyFindingsList_When_Compared_Then_NoIndependenceOrApprovalIsInferred(self):
        output = self.checked(dict(fixture(), findings=[], count=0))
        self.assertEqual({}, output['blockers'])
        self.assertFalse(output['independence_verified'])
        self.assertFalse(output['release_approval'])

    def test_Given_RecordedSeriousRisk_When_OpenOrUncertain_Then_Block(self):
        record = fixture()
        for severity in ('critical', 'high'):
            for status in ('yes', 'unknown'):
                record['findings'][0].update(severity=severity, exploitability=status)
                self.assertEqual({'unresolved_serious_risk': 1}, self.checked(record)['blockers'])

    def test_Given_NonexploitableDecision_When_DispositionIsAbsent_Then_Reject(self):
        record = fixture()
        row = record['findings'][0]
        row['exploitability'] = 'no'
        self.invalid(record)
        row['disposition'] = 'e' * 64
        self.assertEqual({'open': 1}, self.checked(record)['states'])
        self.assertEqual({}, self.checked(record)['blockers'])

    def test_Given_ResidualRisk_When_OverdueOrUnowned_Then_Flag(self):
        record = fixture()
        row = record['findings'][0]
        row.update(severity='medium', due=day(0))
        self.assertEqual({}, self.checked(record)['blockers'])
        row['due'] = day(-1)
        self.assertEqual({'overdue': 1}, self.checked(record)['blockers'])
        row['owner'] = None
        self.invalid(record)

    def test_Given_Correction_When_IndependentRetestSucceeds_Then_RemoveOpenRiskOnly(self):
        record = fixture()
        record['findings'][0].update(correction=correction(), retest=retest())
        result = self.checked(record)
        self.assertEqual({'retested': 1}, result['states'])
        self.assertEqual({}, result['blockers'])
        self.assertFalse(result['release_approval'])

    def test_Given_Correction_When_RetestIsMissingOrFails_Then_PreserveBothBlockers(self):
        record = fixture()
        row = record['findings'][0]
        row['correction'] = correction()
        for check, status in [(None, 'awaiting_retest'), (retest('failed'), 'failed_retest')]:
            row['retest'] = check
            self.assertEqual({status: 1, 'unresolved_serious_risk': 1}, self.checked(record)['blockers'])

    def test_Given_MixedResults_When_Retested_Then_ClearOnlyTheCorrectedRisk(self):
        record = fixture()
        row = record['findings'][0]
        record['findings'].append(dict(row, id='issue-02', severity='critical', due=day(-1)))
        row.update(correction=correction(), retest=retest())
        result = self.checked(dict(record, count=2))
        self.assertEqual({'critical': 1}, result['residual'])
        self.assertEqual({'overdue': 1, 'unresolved_serious_risk': 1}, result['blockers'])

    def test_Given_UnboundProof_When_Submitted_Then_Reject(self):
        for field, bad in [('revision', 'f' * 40), ('configuration', 'f' * 64), ('evidence', 'c' * 64),
                           ('reviewer', 'owner-b'), ('tested', day(1)), ('tested', day(-3)), ('result', 'waived')]:
            record = fixture()
            record['findings'][0].update(correction=correction(), retest=dict(retest(), **{field: bad}))
            self.invalid(record)

    def test_Given_OldAssessment_When_RetestedOnChangedCandidate_Then_FlagScopeForReview(self):
        record = fixture()
        record['original']['revision'] = 'f' * 40
        record['findings'][0].update(correction=correction(), retest=retest())
        result = self.checked(record)
        self.assertEqual({'assessment_scope_changed': 1}, result['blockers'])
        self.assertEqual({'retested': 1}, result['states'])
        record['original']['configuration'] = None
        self.invalid(record)

    def test_Given_ExternalOwner_When_ManagingARisk_Then_AllowTrackingButRejectSelfRetest(self):
        record = fixture()
        row = record['findings'][0]
        row['owner'] = 'assessor-b'
        self.assertEqual({'high': 1}, self.checked(record)['residual'])
        row.update(correction=correction(), retest=retest())
        self.invalid(record)

    def test_Given_FailedRetest_When_UsingTheReportItself_Then_Reject(self):
        record = fixture()
        record['findings'][0].update(correction=correction(), retest=dict(retest('failed'), evidence=record['report']))
        self.invalid(record)

    def test_Given_MissingOrImpossibleChange_When_Retested_Then_Reject(self):
        for change in (None, dict(correction(), applied=day(-4)), dict(correction(), applied=day(1))):
            record = fixture()
            record['findings'][0].update(correction=change, retest=retest())
            self.invalid(record)

    def test_Given_MissingScopeOrIndependence_When_Reviewed_Then_Reject(self):
        for field, value in [('assessor', 'owner-a'), ('roles', ['same', 'same']), ('roles', ['one']),
                             ('roles', ['anonymous', 'guest']),
                             ('reviewed', day(1)), ('scope', []), ('report', 'missing')]:
            self.invalid(dict(fixture(), **{field: value}))
        for label in findings.SCOPE:
            self.invalid(dict(fixture(), scope=list(findings.SCOPE - {label})))

    def test_Given_SubstitutedCandidateOrInventory_When_Compared_Then_Reject(self):
        for field, value in [('configuration', 'd' * 64), ('revision', 'e' * 40), ('schema', True),
                             ('count', True), ('count', 0), ('unexpected', False)]:
            self.invalid(dict(fixture(), **{field: value}))
        record = fixture()
        record['findings'].append(copy.deepcopy(record['findings'][0]))
        self.invalid(dict(record, count=2))

    def test_Given_InvalidRiskOrReferences_When_Checked_Then_Reject(self):
        for field, bad in [('controls', []), ('controls', ['v5.0.0-99.1.1']), ('severity', 'minimal'),
                           ('owner', 'private-canary'), ('due', 'bad-date'), ('disposition', 'f' * 64), ('exploitability', True)]:
            record = fixture()
            record['findings'][0][field] = bad
            self.invalid(record)


class PrivateFileTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)
        self.path = self.root / 'private-canary.json'
        self.path.touch(mode=0o600)
        self.path.write_text(json.dumps(fixture()))

    def invoke(self, code):
        result = subprocess.run([sys.executable, '-m', 'scripts.assurance.findings',
                                 str(self.path), REVISION, CONFIGURATION],
                                cwd=findings.register.ROOT, capture_output=True, text=True, timeout=10)
        self.assertEqual(code, result.returncode)
        self.assertNotIn('private-canary', result.stdout + result.stderr)
        return result

    def test_Given_PrivateInput_When_Invoked_Then_DistinguishBlockersAndMalformedEvidence(self):
        self.assertEqual({'open': 1}, json.loads(self.invoke(2).stdout)['states'])
        self.path.write_text(json.dumps(dict(fixture(), count=0, findings=[])))
        self.assertFalse(json.loads(self.invoke(0).stdout)['independence_verified'])
        self.path.write_text('private-canary')
        result = self.invoke(1)
        self.assertEqual('', result.stdout)
        self.assertEqual('Invalid or unavailable private evidence.\n', result.stderr)

    def test_Given_LoosePermissionsOrAliasing_When_Reading_Then_Reject(self):
        self.path.chmod(0o644)
        with self.assertRaises(ValueError):
            private.read(self.path)
        self.path.chmod(0o600)
        self.root.chmod(0o755)
        with self.assertRaises(ValueError):
            private.read(self.path)
        self.root.chmod(0o700)
        alias = self.root / 'other'
        alias.symlink_to(self.path)
        with self.assertRaises(ValueError):
            private.read(alias)
        alias.unlink()
        os.link(self.path, alias)
        with self.assertRaises(ValueError):
            private.read(self.path)

    def test_Given_CheckoutLocation_When_Reading_Then_Reject(self):
        with patch.object(private.register, 'ROOT', self.root), self.assertRaises(ValueError):
            private.read(self.path)

    def test_Given_MalformedOrOversizedJson_When_Reading_Then_Reject(self):
        with patch.object(private, 'LIMIT', 10), self.assertRaises(ValueError):
            private.read(self.path)
        for content in ('{"same":1,"same":2}', '[NaN]', '[1.0]', ''):
            self.path.write_text(content)
            with self.assertRaises(ValueError):
                private.read(self.path)


if __name__ == '__main__':
    run(19)
