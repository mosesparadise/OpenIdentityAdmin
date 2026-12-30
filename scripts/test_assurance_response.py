"""Exercise offline vulnerability tracking with disposable, non-personal evidence records."""
from contextlib import redirect_stderr, redirect_stdout
from copy import deepcopy
from datetime import date
import hashlib
from io import StringIO
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from assurance import response
from control_runner import run

REVISION, CONFIG = 'a'*40, 'b'*64
TODAY = date(2026, 12, 12)
CASE = 'private-canary'


def intake():
    case = dict(id=CASE, revision=REVISION, configuration=CONFIG, source='dependency',
                component='tool', evidence='c'*64, received='2026-12-01',
                severity='high', owner='lead', triageDue='2026-12-02', due='2026-12-10')
    return dict(schema=1, count=1, cases=[case])


def tracking():
    identity = dict(revision=REVISION, configuration=CONFIG)
    triage = dict(identity, reviewed='2026-12-02', reviewer='triage', outcome='affected', evidence='d'*64, recheck=None)
    case = dict(triage=triage, correction=None, retest=None)
    return dict(identity, schema=1, cases={CASE: case}, intake='1'*64)


class ResponseTests(unittest.TestCase):
    def setUp(self):
        self.intake = intake()
        self.tracking = tracking()
        self.case = self.intake['cases'][0]
        self.row = self.tracking['cases'][CASE]

    def result(self, today=TODAY):
        return response.evaluate(self.intake, self.tracking, REVISION, CONFIG, today)

    def correct(self):
        self.row.update(correction=dict(reference='change', applied='2026-12-05', implementers=['author']),
                        retest=dict(revision=REVISION, configuration=CONFIG, reviewer='assessor', tested='2026-12-10',
                                    evidence='e'*64, result='passed'))

    def test_Given_UntriagedReport_When_DeadlinePasses_Then_EscalateWithoutLeakingIds(self):
        self.row['triage'] = None
        result = self.result()
        self.assertEqual({'untriaged': 1, 'unresolved_serious_risk': 1, 'overdue': 1}, result['blockers'])
        self.assertEqual({'triage': 1, 'resolution': 1}, result['missed'])
        self.assertNotIn(CASE, json.dumps(result))
        self.assertFalse(result['release_approval'])

    def test_Given_LowerResidual_When_DueToday_Then_KeepVisibleAndEscalateTomorrow(self):
        self.case['severity'] = 'medium'
        result = self.result(date(2026, 12, 10))
        self.assertEqual({}, result['blockers'])
        self.assertEqual({'medium': 1}, result['residual'])
        self.assertEqual({'overdue': 1}, self.result(date(2026, 12, 11))['blockers'])

    def test_Given_UnknownSeriousExposure_When_NotYetDue_Then_Block(self):
        self.row['triage']['outcome'] = 'unknown'
        for severity in ('critical', 'high'):
            self.case['severity'] = severity
            self.assertEqual({'unresolved_serious_risk': 1}, self.result(date(2026, 12, 3))['blockers'])

    def test_Given_IndependentNonApplicability_When_RecheckArrives_Then_Reopen(self):
        self.row['triage'].update(outcome='not-affected', recheck='2026-12-12')
        self.assertEqual({}, self.result(date(2026, 12, 11))['residual'])
        self.assertIn('recheck_due', self.result()['blockers'])
        self.assertEqual({}, self.result()['missed'])
        self.assertEqual({'recheck': 1}, self.result(date(2026, 12, 13))['missed'])
        self.row['triage']['reviewer'] = 'lead'
        with self.assertRaises(ValueError):
            self.result()

    def test_Given_UpdatedBuild_When_Rechecked_Then_PreserveOriginalAndRequireCurrentScope(self):
        self.case.update(revision='8'*40, configuration='9'*64)
        self.row['triage'].update(revision='8'*40, configuration='9'*64, outcome='not-affected', recheck='2026-12-20')
        self.assertIn('scope_changed', self.result()['blockers'])
        with patch.dict(self.row['triage'], revision=REVISION, configuration=CONFIG):
            self.assertEqual({}, self.result()['blockers'])
        self.row['triage'].update(outcome='affected', recheck=None)
        self.correct()
        self.assertEqual({'retested': 1}, self.result()['states'])
        self.row['triage']['outcome'] = 'unknown'
        with self.assertRaises(ValueError):
            self.result()

    def test_Given_LatePass_When_Reconciled_Then_PreserveBothHistoricalBreaches(self):
        self.correct()
        self.assertEqual({}, self.result()['missed'])
        self.row['triage']['reviewed'] = '2026-12-04'
        self.row['retest']['tested'] = '2026-12-12'
        result = self.result()
        self.assertEqual({'triage': 1, 'resolution': 1}, result['missed'])
        self.assertEqual({'retested': 1}, result['states'])
        self.assertEqual({}, result['blockers'])

    def test_Given_CorrectionWithoutSuccessfulCheck_When_Tracked_Then_Block(self):
        self.correct()
        self.case['severity'] = 'low'
        self.row['retest']['result'] = 'failed'
        self.assertIn('failed_retest', self.result()['blockers'])
        self.row['retest'] = None
        self.assertIn('awaiting_retest', self.result()['blockers'])

    def test_Given_InvalidRetest_When_Reconciled_Then_Reject(self):
        self.correct()
        for key, value in [('reviewer', 'author'), ('reviewer', 'lead'), ('reviewer', 'triage'),
                           ('evidence', 'd'*64), ('evidence', 'c'*64), ('configuration', '0'*64),
                           ('revision', '0'*40), ('tested', '2026-12-04'), ('tested', '2026-12-13')]:
            with patch.dict(self.row['retest'], {key: value}), self.assertRaises(ValueError):
                self.result()

    def test_Given_MissingDuplicateOrReorderedDates_When_Checked_Then_Reject(self):
        for key, value in [('severity', 'new'), ('triageDue', '2026-11-30'), ('due', '2026-12-01'),
                           ('received', '2026-12-15'), ('owner', '')]:
            with patch.dict(self.case, {key: value}), self.assertRaises(ValueError):
                self.result()
        with patch.dict(self.tracking, {'cases': {}}), self.assertRaises(ValueError):
            self.result()
        self.intake.update(count=2, cases=[self.case, deepcopy(self.case)])
        with self.assertRaises(ValueError):
            self.result()

    def test_Given_MixedCases_When_OnePasses_Then_KeepRemainingRiskVisible(self):
        self.correct()
        self.intake['cases'].append(dict(self.case, id='second'))
        self.intake['count'] = 2
        self.tracking['cases']['second'] = tracking()['cases'][CASE]
        result = self.result()
        self.assertEqual({'retested': 1, 'affected': 1}, result['states'])
        self.assertEqual({'high': 1}, result['residual'])
        self.assertEqual({'overdue': 1, 'unresolved_serious_risk': 1}, result['blockers'])

    def test_Given_PrivateFiles_When_SwappedOrEdited_Then_RejectWithoutEcho(self):
        with TemporaryDirectory() as work:
            source, record = Path(work) / 'intake.json', Path(work) / 'response.json'
            for path in (source, record):
                path.touch(mode=0o600)
            source.write_text(json.dumps(self.intake))
            digest = hashlib.sha256(source.read_bytes()).hexdigest()
            args = [work, REVISION, CONFIG, digest]
            output = StringIO()
            with redirect_stdout(output), redirect_stderr(output), patch.object(response, 'datetime') as clock:
                clock.now.return_value.date.return_value = TODAY
                record.write_text(json.dumps(self.tracking))
                self.assertEqual(1, response.main(args))
                self.tracking['intake'] = digest
                record.write_text(json.dumps(self.tracking))
                self.assertEqual(2, response.main(args))
                self.correct()
                record.write_text(json.dumps(self.tracking))
                self.assertEqual(0, response.main(args))
                source.write_text('{}')
                self.assertEqual(1, response.main(args))
            self.assertNotIn(CASE, output.getvalue())


if __name__ == '__main__':
    run(11)
