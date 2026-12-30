"""Synthetic controls for daily retention review and private, non-destructive output."""
from contextlib import redirect_stderr, redirect_stdout
from copy import deepcopy
from datetime import date, timedelta
import hashlib
from io import StringIO
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from assurance import retention
from control_runner import run

TODAY = date(2028, 3, 1)
REVISION, CONFIG, DIGEST = '1'*40, 'a'*64, 'b'*64
CANARY = 'private-owner'
HOLD = {'id': 'case-1', 'authority': 'records', 'issued': '2028-02-01',
        'review': '2028-04-01', 'release': None}
RELEASE = {'authority': 'records', 'date': '2028-02-29', 'evidence': DIGEST}


def before(days):
    return (TODAY - timedelta(days=days)).isoformat()


def cohort(kind, days):
    return dict(owner=CANARY, days=days, basis=DIGEST, trigger=before(days), dependency='clear',
                decision=dict(reviewer='reviewer', outcome='accepted', date='2028-01-01', review='2029-01-01', evidence=DIGEST),
                expiry='retain', holds=[], **{'class': kind})


class RetentionTests(unittest.TestCase):
    def setUp(self):
        self.rows = {key: cohort(key, period) for key, period in (
            ('platform', 365), ('browser', 365), ('ticket', 365), ('logs', 30), ('ended-sessions', 30))}
        self.record = dict(schema=1, revision=REVISION, configuration=CONFIG,
                           observed=before(0), cohorts=self.rows)
        self.row = self.rows['logs']

    def check(self):
        return retention.evaluate(self.record, REVISION, CONFIG, TODAY)

    def invalid(self, source, field, *values):
        original = source[field]
        for value in values:
            with self.subTest(field=field, value=value), self.assertRaises(ValueError):
                source[field] = value
                self.check()
        source[field] = original

    def test_Given_ProposedBoundaries_When_Reviewed_Then_NeverAuthorizeDisposal(self):
        self.assertEqual(dict(scope='retention-review', count=5, custom=0, past_period=0,
                              states={'retain': 5}, blockers={}, disposal_authorized=False,
                              release_approval=False), self.check())
        self.row.update(trigger=before(31), expiry='review')
        self.assertEqual({'expiry_review_due': 1}, self.check()['blockers'])
        self.invalid(self.row, 'expiry', 'delete', 'retain', 'hold', 'preserve')

    def test_Given_MissingOrUnexpectedScope_When_Evaluated_Then_Reject(self):
        self.invalid(self.record, 'schema', True, 2)
        self.invalid(self.record, 'observed', before(1), before(-1), '2028-02-30')
        self.invalid(self.record, 'revision', '2'*40)
        self.invalid(self.record, 'configuration', '3'*64)
        self.invalid(self.row, 'class', 'logs-other', 'browser')
        self.invalid(self.record, 'cohorts', {}, None, dict(self.rows, **{'?': self.row}))

    def test_Given_CustomPeriods_When_Reviewed_Then_KeepSeparateCounts(self):
        self.rows['backup'] = cohort('other', 45)
        self.rows['logs-2'] = cohort('logs', 90)
        self.assertEqual(2, self.check()['custom'])
        self.invalid(self.row, 'days', True, 0, -1, 36501, '30')
        self.invalid(self.row, 'trigger', None, before(-1))
        self.invalid(self.row, 'basis', 'bad')

    def test_Given_IncompleteDecisions_When_Reviewed_Then_ReportEachGap(self):
        decision = self.row['decision']
        self.invalid(self.row, 'owner', None, ' ')
        self.invalid(decision, 'reviewer', CANARY, None)
        self.invalid(decision, 'date', before(-1))
        self.invalid(decision, 'review', '2028-01-01')
        self.invalid(decision, 'evidence', 'x')
        decision['review'] = before(0)
        self.rows['browser']['decision'] = None
        self.assertEqual({'schedule_review_due': 1, 'pending_decision': 1}, self.check()['blockers'])

    def test_Given_ConditionalOrRejectedDecisions_When_Checked_Then_BlockBoth(self):
        self.row['decision']['outcome'] = 'conditional'
        self.rows['ticket']['decision']['outcome'] = 'rejected'
        self.assertEqual({'unresolved_decision': 2}, self.check()['blockers'])
        self.invalid(self.row['decision'], 'outcome', None, True, 'unknown')

    def test_Given_Dependencies_When_Elapsed_Then_PreserveUntilReconciled(self):
        self.row.update(trigger=before(31), expiry='preserve', dependency='linked')
        self.assertEqual(1, self.check()['past_period'])
        self.assertEqual(1, self.check()['states']['preserve'])
        self.row.update(dependency='unknown')
        self.assertEqual({'unknown_dependency': 1}, self.check()['blockers'])
        self.invalid(self.row, 'dependency', 'clear', None)
        self.invalid(self.row, 'expiry', 'review')

    def test_Given_OverlappingHolds_When_OneReleased_Then_ProtectTheCohort(self):
        first = dict(HOLD, release=RELEASE)
        second = dict(HOLD, id='case-2', review=before(0))
        self.row.update(holds=[first, second], expiry='hold', trigger=before(31))
        self.assertEqual({'hold_review_due': 1}, self.check()['blockers'])
        self.invalid(self.row, 'expiry', 'review', 'retain')
        second['release'] = RELEASE
        self.row.update(expiry='review')
        self.assertEqual({'expiry_review_due': 1}, self.check()['blockers'])

    def test_Given_InvalidHoldOrRelease_When_Checked_Then_Reject(self):
        self.invalid(self.row, 'holds', None, [HOLD, HOLD], [dict(HOLD, issued=before(-1))],
                     [dict(HOLD, review='2028-01-01')])
        hold = dict(HOLD, release=RELEASE)
        self.row.update(holds=[hold])
        self.assertFalse(self.check()['blockers'])
        self.invalid(hold, 'release', dict(RELEASE, authority='other'), dict(RELEASE, date=before(-1)),
                     dict(RELEASE, date='2028-01-31'), dict(RELEASE, evidence=None))

    def test_Given_OneDueHoldAndUnknownDependency_When_Shared_Then_CountTheHoldOnce(self):
        for row in (self.row, self.rows['ticket']):
            row.update(holds=[dict(HOLD, review=before(0))], expiry='hold')
        self.row['dependency'] = 'unknown'
        self.assertEqual({'hold_review_due': 1, 'unknown_dependency': 1}, self.check()['blockers'])
        self.assertEqual(2, self.check()['states']['hold'])

    def test_Given_SharedHold_When_RecordsDisagree_Then_Reject(self):
        self.row.update(holds=[HOLD], expiry='hold')
        self.rows['ticket'].update(holds=[deepcopy(HOLD)], expiry='hold')
        self.assertEqual(2, self.check()['states']['hold'])
        self.rows['ticket'].update(holds=[dict(HOLD, release=RELEASE)], expiry='retain')
        with self.assertRaises(ValueError):
            self.check()

    def test_Given_PrivateFile_When_InvalidOrChanged_Then_RejectWithoutDisclosure(self):
        with TemporaryDirectory() as root, patch.object(retention, 'datetime') as clock:
            clock.now.return_value.date.return_value = TODAY
            path = Path(root) / 'daily.json'
            output = StringIO()

            def exercise(expected, content):
                path.write_bytes(content)
                path.chmod(0o600)
                args = [str(path), REVISION, CONFIG, hashlib.sha256(content).hexdigest()]
                self.assertEqual(expected, retention.main(args))
                self.assertEqual(content, path.read_bytes())
                return args

            with redirect_stdout(output), redirect_stderr(output):
                data = json.dumps(self.record).encode()
                args = exercise(0, data)
                for invalid in ([], args[:3], args + ['extra'], args[:3] + [DIGEST]):
                    self.assertEqual(1, retention.main(invalid))
                path.chmod(0o644)
                self.assertEqual(1, retention.main(args))
                exercise(1, data.replace(b'"schema": 1', b'"schema": 1, "schema": 1'))
                exercise(1, data.replace(b'"days": 30', b'"days": 30.0'))
                self.row['decision'] = None
                exercise(2, json.dumps(self.record).encode())
                self.assertEqual(1, retention.main(args))
            self.assertNotIn(CANARY, output.getvalue())
            self.assertNotIn(root, output.getvalue())


if __name__ == '__main__':
    run(11)
