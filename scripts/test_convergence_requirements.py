"""Verify exact requirement scope and rejection of incomplete or substituted review inputs."""
from pathlib import Path
from tempfile import TemporaryDirectory
import json
import shutil
import subprocess
import sys
import unittest

from control_runner import run
from test_convergence import ConvergenceTests
from test_convergence_rehearsal import RehearsalTests
from test_convergence_workflow import WorkflowTests
from convergence import requirements as review


class RequirementTests(unittest.TestCase):
    def setUp(self):
        folder = TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name).resolve()
        self.source = review.register.ROOT
        self.items = review.matrix()
        for path in {review.PRD, review.MATRIX, Path('docs/roadmap.md')}:
            (self.root / path).parent.mkdir(parents=True, exist_ok=True)
            shutil.copy(self.source / path, self.root / path)
        for item in self.items:
            for filename in item.sources:
                output = self.root / filename
                output.parent.mkdir(parents=True, exist_ok=True)
                if not output.exists():
                    output.write_text('fixture')

    def reject(self, old, new, path=review.MATRIX):
        file = self.root / path
        original = file.read_text()
        self.assertIn(old, original)
        file.write_text(original.replace(old, new, 1))
        try:
            with self.assertRaises(ValueError):
                review.matrix(self.root)
        finally:
            file.write_text(original)

    def test_Given_CurrentRequirements_When_Reviewed_Then_AllRowsHaveSourcesAndNoInferredPass(self):
        result = review.report(self.root)
        self.assertEqual({'Both': 13, 'Browser': 23, 'Shared': 2, 'Later': 1}, result['scope'])
        self.assertEqual(38, len(set(result['r1'])))
        self.assertNotIn('FR-20', result['r1'])
        self.assertEqual(39, len(result['requirements']))
        self.assertFalse(result['release_approval'])
        self.assertEqual(0, result['observations'])
        self.assertIn('500 ms', next(r.title for r in self.items if r.id == 'NFR-04'))

    def test_Given_ChangedApprovedThresholdOrRoadmap_When_Compared_Then_RequireReview(self):
        self.reject('500 ms', '600 ms', review.PRD)
        self.reject('| FR-02 ', '| FR-01 ', 'docs/roadmap.md')
        self.reject('| Outside R1 |', '| Complete |', 'docs/roadmap.md')
        self.reject('| Ongoing |', '| Outside R1  |', 'docs/roadmap.md')
        self.reject('| Ongoing |', '| Ongoing', 'docs/roadmap.md')
        self.reject('| Every task, M01-G |', '|   |', 'docs/roadmap.md')

    def test_Given_MissingDuplicateOrExtraRow_When_Compared_Then_Reject(self):
        row = next(r for r in (self.root / review.MATRIX).read_text().splitlines() if r.startswith('| FR-24 '))
        self.reject(row + '\n', '')
        self.reject(row, row + '\n' + row)
        self.reject('| FR-01 ', '| FR-02 ')
        self.reject('| NFR-14 ', '| NFR-15 ')

    def test_Given_WeakenedScopeOrMissingReviewer_When_Checked_Then_Reject(self):
        self.reject('| Browser |', '| Both |')
        self.reject('| Both |', '| Shared |')
        self.reject('| Later |', '| Both |')
        self.reject('| API |', '| unassigned |')
        self.reject(self.items[0].reject, '')
        self.reject(self.items[0].verify, self.items[0].reject)
        self.reject(self.items[0].verify, '  ' + self.items[0].reject + '  ')
        for key in ('FR-09', 'FR-17', 'FR-21', 'NFR-14'):
            owner = next(r.owner for r in self.items if r.id == key)
            self.reject(f'| {key} | {owner} | Browser |', f'| {key} | {owner} | Both |')

    def test_Given_MislabeledReferencesOrPathEscape_When_Read_Then_Reject(self):
        self.reject('[018]', '[019]')
        self.reject('[quality]', '[evaluation]')
        self.reject('../018-', '../../../018-')
        self.reject('[018]', '[018](https://example.test) [018]')
        self.reject('[018]', '[018](../018-application-list/verification.md) [018]')

    def test_Given_EmptyMissingOrIndirectSource_When_Read_Then_Reject(self):
        path = self.root / self.items[0].sources[0]
        path.write_bytes(b'')
        with self.assertRaises(ValueError):
            review.matrix(self.root)
        path.unlink()
        with self.assertRaises(ValueError):
            review.matrix(self.root)
        path.symlink_to(self.root / review.PRD)
        with self.assertRaises(ValueError):
            review.matrix(self.root)

    def test_Given_RealCheckout_When_Exported_Then_ReproduceTheReviewedMatrix(self):
        command = [sys.executable, '-m', 'scripts.convergence.requirements']
        output = subprocess.check_output(command, cwd=self.source)
        self.assertEqual(review.report()['r1'], json.loads(output)['r1'])
        self.assertEqual(output, subprocess.check_output(command, cwd=self.source))


if __name__ == '__main__':
    run(19)
