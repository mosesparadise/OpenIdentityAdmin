"""Require a complete worklist independent of approval and evidence claims."""
from contextlib import redirect_stderr, redirect_stdout
from datetime import timedelta
from io import StringIO
import json
from pathlib import Path
import subprocess
import sys
from unittest.mock import patch

from assurance import worklist
from control_runner import run
from test_assurance import RegisterFixture, ROOT, TODAY


class WorklistTests(RegisterFixture):
    def test_Given_CurrentCatalogue_When_Listing_Then_AllLevelsAndConditionalControlsRemain(self):
        report = worklist.report(self.root)
        controls = report['controls']
        self.assertEqual(345, len({row['control'] for row in controls}))
        self.assertEqual(17, len({row['chapter'] for row in controls}))
        self.assertEqual(80, len({row['section'] for row in controls}))
        self.assertEqual({'1': 70, '2': 183, '3': 92}, report['totals']['level'])
        self.assertEqual({'expected': 138, 'mixed': 150, 'conditional': 39, 'deployment': 18}, report['totals']['triage'])
        self.assertEqual({'all_fields': 12, 'empty': 333}, report['totals']['references'])
        self.assertEqual({'pending': 345}, report['totals']['applicability'])
        self.assertEqual({'not_assessed': 345}, report['totals']['result'])
        self.assertEqual(7, len(report['unassigned_roles']))
        self.assertEqual(345, report['unassigned_controls'])
        self.save(reversed(self.rows))
        self.assertEqual(report, worklist.report(self.root))

    def test_Given_NamedDeliveryRole_When_Listing_Then_DecisionsStayPendingAndNamesPrivate(self):
        path = self.root / 'docs/assurance/roles.json'
        roles = json.loads(path.read_bytes())
        roles['AUTH']['named_owner'] = 'private-canary'
        path.write_text(json.dumps(roles))
        report = worklist.report(self.root)
        self.assertEqual(191, report['unassigned_controls'])
        self.assertNotIn('AUTH', report['unassigned_roles'])
        self.assertIn('SEC', report['unassigned_roles'])
        self.assertEqual({'pending': 345}, report['totals']['applicability'])
        self.assertNotIn('private-canary', json.dumps(report))

    def test_Given_PrivateManualReference_When_Listing_Then_OnlyFieldPresenceSurvives(self):
        self.rows[0].update(manual_assessment='private-canary', evidence_scope='  ')
        self.save()
        report = worklist.report(self.root)
        row = report['controls'][0]
        self.assertEqual('partial', row['references'])
        self.assertEqual(['implementation', 'record', 'date', 'scope'], row['missing'])
        self.assertNotIn('private-canary', json.dumps(report))

    def test_Given_MixedDecisions_When_Listing_Then_NoDecisionIsReclassified(self):
        for index, result in enumerate(('pass', 'fail', 'exception', 'not_applicable')):
            original = self.rows[index]
            self.rows[index] = dict(self.assessed(result), **{k: original[k] for k in ('control_id', 'source_id', 'level')})
        self.rows[4]['applicability'] = 'applicable'
        self.save()
        report = worklist.report(self.root)
        self.assertEqual({'pass': 1, 'fail': 1, 'exception': 1, 'not_applicable': 1, 'not_assessed': 341},
                         report['totals']['result'])
        self.assertEqual({'applicable': 4, 'not_applicable': 1, 'pending': 340}, report['totals']['applicability'])
        self.assertNotIn('synthetic', json.dumps(report).lower())

    def reject(self):
        self.save()
        out, err = StringIO(), StringIO()
        with redirect_stdout(out), redirect_stderr(err):
            self.assertEqual(1, worklist.main(self.root))
        self.assertEqual('', out.getvalue())
        self.assertEqual('Cannot verify the ASVS register.\n', err.getvalue())

    def test_Given_ExpiredException_When_Listing_Then_RejectTheWholeSnapshot(self):
        self.rows[0] = self.assessed('exception')
        self.rows[0]['exception_expiry'] = (TODAY - timedelta(days=1)).isoformat()
        self.reject()

    def test_Given_InvalidLastControl_When_Listing_Then_NoPartialOutputOrDiagnosticLeak(self):
        self.rows[-1]['control_id'] = 'private-canary'
        self.reject()

    def test_Given_ChangedFileAfterRead_When_Listing_Then_ParseOnlyTheVerifiedBytes(self):
        path = self.root / worklist.register.PIN['path']
        read = Path.read_bytes

        def replace_after_read(file):
            data = read(file)
            if file == path:
                file.write_bytes(data.replace(b'V1,Encoding', b'V2,Encoding', 1))
            return data

        with patch.object(Path, 'read_bytes', replace_after_read):
            self.assertEqual('V1', worklist.report(self.root)['controls'][0]['chapter'])
        self.assertIn(b'V2,Encoding', read(path))
        self.reject()

    def test_Given_UnknownRoleCode_When_Listing_Then_NoUnreviewedLabelIsPublished(self):
        path = self.root / 'docs/assurance/roles.json'
        roles = json.loads(path.read_bytes())
        roles['PRIVATE'] = roles['AUTH']
        path.write_text(json.dumps(roles))
        self.reject()

    def test_Given_Repository_When_InvokedAsModule_Then_PrintOnlyTheValidatedReport(self):
        result = subprocess.run([sys.executable, '-m', 'scripts.assurance.worklist'],
                                cwd=ROOT, text=True, capture_output=True, timeout=10)
        self.assertEqual(0, result.returncode)
        self.assertEqual('', result.stderr)
        self.assertEqual(worklist.report(ROOT), json.loads(result.stdout))


if __name__ == '__main__':
    run(9)
