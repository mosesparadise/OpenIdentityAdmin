"""Permanent integrity controls for review notes and candidate regressions."""
from contextlib import redirect_stderr, redirect_stdout
from io import StringIO
import shutil

from assurance import reviews
from control_runner import run
from test_assurance import RegisterFixture, ROOT


class ReviewTests(RegisterFixture):
    def setUp(self):
        super().setUp()
        self.tasks = self.root / reviews.TASKS
        self.tasks.parent.mkdir(parents=True)
        self.tasks.write_text(''.join(
            f'- [{"x" if n <= 3 else " "}] T{n:03} Synthetic\n' for n in range(1, 21)))
        folder = self.root / reviews.NOTES
        if folder.exists():
            shutil.rmtree(folder)
        folder.mkdir()
        self.note = folder / 'T003.md'
        self.source = self.root / 'src/Policy.cs'
        self.test = self.root / 'tests/PolicyTests.cs'
        for path in (self.source, self.test):
            path.parent.mkdir(exist_ok=True)
        self.source.write_text('public class Policy {}')
        self.test.write_text('[Theory]\n[InlineData("synthetic")]\n'
                             'public async Task Given_Input_When_Checked_Then_Reject(string input) {}')
        self.content = self.notes()
        self.note.write_text(self.content)

    def notes(self):
        lines = ['# T003 · Synthetic', '## Evidence',
                 '- Policy · `src/Policy.cs` · `tests/PolicyTests.cs#Given_Input_When_Checked_Then_Reject`',
                 '- Storage · `src/Policy.cs` · `manual`']
        _, official, _ = reviews.register.snapshot(self.root)
        section = None
        for row in official.values():
            if row['chapter_id'] not in ('V1', 'V2'):
                continue
            if section != row['section_id']:
                section = row['section_id']
                lines.append(f"## {section} · {row['section_name']}")
            label = {'V1.1.1': 'Policy', 'V1.1.2': 'Storage'}.get(row['req_id'], 'external')
            lines.append(f"- `v5.0.0-{row['req_id'][1:]}` · {label} · Inspect synthetic {row['req_id']} · Scope requires synthetic evidence")
        return '\n'.join(lines) + '\n'

    def reject(self, before, after):
        self.assertIn(before, self.content)
        self.note.write_text(self.content.replace(before, after, 1))
        with self.assertRaises(ValueError):
            reviews.inventory(self.root)

    def test_Given_ChapterPair_When_Checked_Then_ManualStepsRemainDistinct(self):
        items = reviews.inventory(self.root)
        self.assertEqual('v5.0.0-1.1.1', items[0].control)
        self.assertEqual('tests/PolicyTests.cs#Given_Input_When_Checked_Then_Reject', items[0].regression)
        self.assertEqual(('src/Policy.cs', 'manual'), (items[1].source, items[1].regression))
        self.assertEqual(('', 'manual'), (items[-1].source, items[-1].regression))

    def test_Given_ChapterMap_When_Expanded_Then_CoverEveryOfficialChapterExactlyOnce(self):
        self.assertEqual(list(range(1, 18)), [n for group in reviews.CHAPTERS.values() for n in group])
        self.assertEqual([f'T{n:03}' for n in range(3, 14)], list(reviews.CHAPTERS))

    def test_Given_CompletedTask_When_NoteIsMissingOrExtra_Then_Reject(self):
        extra = self.note.with_name('T004.md')
        extra.touch()
        with self.assertRaises(ValueError):
            reviews.inventory(self.root)
        extra.unlink()
        self.note.unlink()
        with self.assertRaises(ValueError):
            reviews.inventory(self.root)

    def test_Given_UnfinishedPriorTask_When_Checking_Then_Reject(self):
        self.tasks.write_text(self.tasks.read_text().replace('[x] T002', '[ ] T002'))
        with self.assertRaises(ValueError):
            reviews.inventory(self.root)

    def test_Given_OmittedOrRepeatedControlOrWrongSection_When_Checking_Then_Reject(self):
        self.reject(self.content.splitlines()[-1], '')
        self.reject('v5.0.0-1.1.2', 'v5.0.0-1.1.1')
        self.reject('## V1.1', '## V2.1')

    def test_Given_BrokenReviewLinkOrMissingDetail_When_Checking_Then_Reject(self):
        self.reject(' · Policy · ', ' · Unknown · ')
        self.reject(' · Storage · ', ' · external · ')
        self.reject('- Storage ·', '- Policy ·')
        self.reject('Scope requires synthetic evidence', 'TBD')
        self.reject('Inspect synthetic V1.1.1', 'Inspect synthetic V1.1.2')

    def test_Given_NoSource_When_Reviewing_Then_RequireAnExplicitScopeQuestion(self):
        self.reject(' · external · ', ' · manual · ')
        self.reject('V1.2.1 · Scope requires', 'V1.2.1 · Request')

    def test_Given_MisdirectedReference_When_Checking_Then_Reject(self):
        for invalid in ('src/../tests/PolicyTests.cs', 'src/Missing.cs', 'tests/PolicyTests.cs', str(self.source)):
            self.reject('src/Policy.cs', invalid)
        alias = self.source.with_name('Alias.cs')
        alias.symlink_to(self.test)
        self.reject('src/Policy.cs', 'src/Alias.cs')

    def test_Given_MissingOrRenamedRegression_When_Checking_Then_Reject(self):
        self.reject('tests/PolicyTests.cs', 'tests/Missing.cs')
        self.reject('Then_Reject', 'Then_Allow')

    def test_Given_DuplicateSkippedOrUnattributedMethod_When_Checking_Then_Reject(self):
        code = self.test.read_text()
        for invalid in (code + '\n' + code, code.replace('Theory', 'Theory(Skip = "deferred")'),
                        code.replace('[Theory]', ''), code.replace('public', 'private')):
            self.test.write_text(invalid)
            with self.assertRaises(ValueError):
                reviews.inventory(self.root)

    def test_Given_DisabledOrAmbiguousTests_When_Checking_Then_Reject(self):
        code = self.test.read_text()
        for invalid in (code.replace('Theory', 'Theory(Explicit = true)'), '/*\n' + code + '\n*/',
                        '#if false\n' + code + '\n#endif', 'var s = """\n' + code + '\n""";',
                        'var s = @"\n' + code + '\n";'):
            self.test.write_text(invalid)
            with self.assertRaises(ValueError):
                reviews.inventory(self.root)

    def test_Given_Failure_When_Reporting_Then_NoPartialOutputOrPrivateText(self):
        self.note.write_text('private-canary')
        out, err = StringIO(), StringIO()
        with redirect_stdout(out), redirect_stderr(err):
            self.assertEqual(1, reviews.main(self.root))
        self.assertEqual('', out.getvalue())
        self.assertNotIn('private-canary', err.getvalue())
        self.assertIn('Cannot reconcile', err.getvalue())


if __name__ == '__main__':
    run(12)
