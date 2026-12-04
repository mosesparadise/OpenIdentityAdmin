"""Prove mirror preparation preserves repository trust and fails before partial configuration."""
from contextlib import redirect_stderr
from datetime import UTC, date, datetime
from io import StringIO
from pathlib import Path
import re
import subprocess
import tempfile
import unittest
from unittest.mock import patch
from control_runner import run
from prepare_browser_archive import archive_uri, main, prepare, rewrite

ROOT = Path(__file__).resolve().parents[1]
DAY = date(2026, 12, 31)
SOURCE = ('Types: deb deb-src\nURIs: http://azure.archive.ubuntu.com/ubuntu/\n'
          'Suites: noble noble-updates noble-backports\nComponents: main restricted universe multiverse\n'
          'Signed-By: /usr/share/keyrings/ubuntu-archive-keyring.gpg\n')


class BrowserArchiveTests(unittest.TestCase):
    """Use synthetic files only; no system repository, package manager or network is touched."""

    def test_Given_deb822_sources_When_rewriting_Then_only_exact_archive_tokens_change(self):
        """Preserve signatures, suites, disabled flags, comments, multiline URIs and other repositories."""
        source = ('# http://azure.archive.ubuntu.com/ubuntu/\n' + SOURCE +
                  '\nEnabled: no\nURIs: https://azure.archive.ubuntu.com/ubuntu\n'
                  ' https://security.ubuntu.com/ubuntu/\nSigned-By:\n inline-key-material\n')
        expected = source.replace('URIs: http://azure.archive.ubuntu.com', 'URIs: http://archive.ubuntu.com')
        expected = expected.replace('URIs: https://azure.archive.ubuntu.com', 'URIs: https://archive.ubuntu.com')
        self.assertEqual(expected, rewrite(source, True, DAY))
        self.assertEqual(expected, rewrite(expected, True, DAY))
        continuation = 'URIs: https://security.ubuntu.com/ubuntu/\r\n http://azure.archive.ubuntu.com/ubuntu\r\n'
        self.assertEqual(continuation.replace('azure.archive.', 'archive.'), rewrite(continuation, True, DAY))

    def test_Given_HostedMirrorList_When_Preparing_Then_OneUtcSnapshotServesAllHostedSources(self):
        """The runner's local mirror list prioritizes Azure; replacing direct hostnames alone was a no-op."""
        hosted_selector = 'mirror+file:/etc/apt/apt-mirrors.txt'
        hosted = SOURCE.replace('http://azure.archive.ubuntu.com/ubuntu/', hosted_selector)
        expected = SOURCE.replace('http://azure.archive.ubuntu.com/ubuntu/', 'https://snapshot.ubuntu.com/ubuntu/20261231T000000Z/')
        self.assertEqual(expected, rewrite(hosted, True, DAY))
        legacy = 'deb ' + hosted_selector + ' noble main\n'
        self.assertEqual('deb https://snapshot.ubuntu.com/ubuntu/20261231T000000Z/ noble main\n', rewrite(legacy, False, DAY))
        for invalid in [hosted_selector + '?x=1', hosted_selector + '.other',
                        hosted_selector.replace('mirror+file:', 'file:'),
                        hosted_selector.replace('/etc/apt/', '/other/')]:
            with self.subTest(uri=invalid), self.assertRaises(ValueError):
                archive_uri(invalid, DAY)
        with tempfile.TemporaryDirectory() as directory, patch('prepare_browser_archive.subprocess.run') as execute:
            root = Path(directory)
            (root / 'apt.conf.d').mkdir()
            path = root / 'sources.list.d' / 'ubuntu.sources'
            path.parent.mkdir()
            before = datetime(2026, 12, 31, 23, 59, 59, tzinfo=UTC)
            after = datetime(2027, 1, 1, tzinfo=UTC)
            execute.return_value.stderr = ''
            for instant, stamp in [(before, '20261231'), (after, '20270101')]:
                path.write_text(hosted)
                other = root / 'sources.list'
                other.write_text(legacy)
                with patch('prepare_browser_archive.datetime') as clock:
                    clock.now.return_value = instant
                    prepare(root)
                    clock.now.assert_called_once_with(UTC)
                self.assertEqual(expected.replace('20261231', stamp), path.read_text())
                self.assertEqual(f'deb https://snapshot.ubuntu.com/ubuntu/{stamp}T000000Z/ noble main\n',
                                 other.read_text())
                execute.assert_called_once_with(['apt-get', '--error-on=any', 'update'], check=True, timeout=420,
                                              stderr=subprocess.PIPE, text=True)
                execute.reset_mock()

    def test_Given_legacy_sources_When_rewriting_Then_options_and_comments_are_preserved(self):
        """Constrain changes to the URI after the optional apt options, without weakening signed-by."""
        source = ('# deb http://azure.archive.ubuntu.com/ubuntu noble main\n'
                  'deb [arch=amd64 signed-by=/keyring.gpg] http://azure.archive.ubuntu.com/ubuntu noble main\n'
                  'deb-src https://azure.archive.ubuntu.com/ubuntu/ noble-updates universe # retain\n'
                  'deb https://security.ubuntu.com/ubuntu noble-security main\n')
        expected = source.replace('] http://azure.archive.', '] http://archive.')
        expected = expected.replace('deb-src https://azure.archive.', 'deb-src https://archive.')
        self.assertEqual(expected, rewrite(source, False, DAY))
        self.assertEqual(expected, rewrite(expected, False, DAY))

    def test_Given_ambiguous_regional_references_When_rewriting_Then_preparation_rejects_them(self):
        """No credentials, ports, path/query substitution, lookalike host or misplaced field is accepted."""
        for uri in ['ftp://azure.archive.ubuntu.com/ubuntu', 'http://user@azure.archive.ubuntu.com/ubuntu',
                    'http://azure.archive.ubuntu.com:80/ubuntu', 'http://azure.archive.ubuntu.com/other',
                    'http://azure.archive.ubuntu.com/ubuntu?x=1', 'http://azure.archive.ubuntu.com/ubuntu#x',
                    'http://azure.archive.ubuntu.com.evil/ubuntu', 'http://AZURE.archive.ubuntu.com/ubuntu']:
            with self.subTest(uri=uri), self.assertRaises(ValueError):
                archive_uri(uri, DAY)
        for source, deb822 in [('Signed-By: http://azure.archive.ubuntu.com/ubuntu\n', True),
                               (' http://azure.archive.ubuntu.com/ubuntu\n', True),
                               ('URIs: http://azure.archive.ubuntu.com/ubuntu\n', False),
                               ('deb http://other/ubuntu azure.archive.ubuntu.com main\n', False)]:
            with self.subTest(source=source), self.assertRaises(ValueError):
                rewrite(source, deb822, DAY)

    def test_Given_multiple_files_When_one_is_invalid_Then_no_source_is_written(self):
        """Validate the full set before mutation and reject missing files or symbolic source redirection."""
        with tempfile.TemporaryDirectory() as directory, patch('prepare_browser_archive.subprocess.run') as execute:
            root = Path(directory)
            (root / 'apt.conf.d').mkdir()
            with self.assertRaises(ValueError):
                prepare(root)
            first = root / 'sources.list'
            first.write_text('deb http://azure.archive.ubuntu.com/ubuntu noble main\n')
            original = first.read_bytes()
            second = root / 'sources.list.d' / 'ubuntu.sources'
            second.parent.mkdir()
            second.write_text('URIs: http://azure.archive.ubuntu.com/other\n')
            with self.assertRaises(ValueError):
                prepare(root)
            self.assertEqual(original, first.read_bytes())
            second.unlink()
            second.symlink_to(first)
            with self.assertRaises(ValueError):
                prepare(root)
            self.assertEqual(original, first.read_bytes())
            execute.assert_not_called()

    def test_Given_two_sources_When_second_write_fails_Then_first_source_is_restored(self):
        """A file that stays unwritable must not prevent rollback of earlier changes."""
        with tempfile.TemporaryDirectory() as directory, patch('prepare_browser_archive.subprocess.run') as execute:
            root = Path(directory)
            (root / 'apt.conf.d').mkdir()
            first = root / 'sources.list'
            second = root / 'sources.list.d' / 'ubuntu.sources'
            second.parent.mkdir()
            original = b'deb http://azure.archive.ubuntu.com/ubuntu noble main\r\n'
            first.write_bytes(original)
            second.write_text(SOURCE)
            write = Path.write_bytes

            def write_source(path, content):
                if path == second:
                    raise PermissionError('unwritable source')
                return write(path, content)

            with patch.object(Path, 'write_bytes', write_source), self.assertRaises(PermissionError):
                prepare(root)
            self.assertEqual(original, first.read_bytes())
            self.assertEqual(SOURCE, second.read_text())
            execute.assert_not_called()

    def test_Given_changed_sources_When_refreshing_Then_failure_propagates_without_retry(self):
        """One bounded index refresh follows validated writes; an already prepared tree is idempotent."""
        with tempfile.TemporaryDirectory() as directory, patch('prepare_browser_archive.subprocess.run') as execute:
            root = Path(directory)
            (root / 'apt.conf.d').mkdir()
            source = root / 'sources.list.d' / 'ubuntu.sources'
            source.parent.mkdir()
            source.write_text(SOURCE)
            source.chmod(0o640)
            prepare(root)
            execute.assert_called_once_with(['apt-get', '--error-on=any', 'update'], check=True, timeout=420)
            self.assertEqual(SOURCE.replace('azure.archive.', 'archive.'), source.read_text())
            self.assertEqual(0o640, source.stat().st_mode & 0o777)
            prepare(root)
            self.assertEqual(1, execute.call_count)
            for failure in [subprocess.CalledProcessError(1, 'apt-get'), subprocess.TimeoutExpired('apt-get', 420)]:
                source.write_text(SOURCE)
                execute.reset_mock()
                execute.side_effect = failure
                with self.assertRaises(type(failure)):
                    prepare(root)
                self.assertEqual(1, execute.call_count)
                self.assertEqual(SOURCE, source.read_text())

    def test_Given_dated_snapshot_server_errors_When_refreshing_Then_canonical_archives_preserve_each_source(self):
        """Recover one time using authenticated apt configuration for both deb822 and legacy declarations."""
        selector = 'mirror+file:/etc/apt/apt-mirrors.txt'
        hosted = SOURCE.replace('http://azure.archive.ubuntu.com/ubuntu/', selector)
        security = hosted.replace('noble noble-updates noble-backports', 'noble-security')
        legacy = 'deb [arch=amd64 signed-by=/keyring.gpg] ' + selector + ' noble-security main # preserved\n'
        instant = datetime(2026, 12, 31, tzinfo=UTC)
        base = 'E: Failed to fetch https://snapshot.ubuntu.com/ubuntu/20261231T000000Z/dists/'
        transient = base + 'noble/InRelease  502  Bad Gateway\n' + base + 'noble-updates/InRelease  503  Service Unavailable\n'
        failure = subprocess.CalledProcessError(100, 'apt-get', stderr=transient)
        with tempfile.TemporaryDirectory() as directory, patch('prepare_browser_archive.datetime') as clock:
            clock.now.return_value = instant
            root = Path(directory)
            (root / 'apt.conf.d').mkdir()
            path = root / 'sources.list.d' / 'ubuntu.sources'
            path.parent.mkdir()
            path.write_text(hosted + '\n' + security)
            old = root / 'sources.list'
            old.write_text(legacy)
            with patch('prepare_browser_archive.subprocess.run', side_effect=[failure, subprocess.CompletedProcess([], 0)]) as execute:
                with redirect_stderr(StringIO()):
                    prepare(root)
            self.assertEqual(2, execute.call_count)
            expected = hosted.replace(selector, 'https://archive.ubuntu.com/ubuntu/') + '\n'
            self.assertEqual(expected + security.replace(selector, 'https://security.ubuntu.com/ubuntu/'), path.read_text())
            self.assertEqual(legacy.replace(selector, 'https://security.ubuntu.com/ubuntu/'), old.read_text())
            for call in execute.call_args_list:
                self.assertEqual((['apt-get', '--error-on=any', 'update'],), call.args)
                self.assertTrue(call.kwargs['check'])
                self.assertEqual(420, call.kwargs['timeout'])

    def test_Given_other_failures_or_failed_alternate_When_refreshing_Then_rollback_is_complete(self):
        """Forbid alternative origins on trust and other errors and restore originals if the alternate also fails."""
        hosted = SOURCE.replace('http://azure.archive.ubuntu.com/ubuntu/', 'mirror+file:/etc/apt/apt-mirrors.txt')
        instant = datetime(2026, 12, 31, tzinfo=UTC)
        upstream = 'E: Failed to fetch https://snapshot.ubuntu.com/ubuntu/20261231T000000Z/dists/noble/InRelease  503  Service Unavailable'
        def error(text):
            return subprocess.CalledProcessError(100, 'apt-get', stderr=text)

        cases = [[error(upstream.replace('503', '403'))], [error(upstream.replace('20261231', '20261230'))],
                 [error(upstream.replace('snapshot.ubuntu.com', 'archive.ubuntu.com'))], [error(upstream + '\nW: GPG error: NO_PUBKEY')],
                 [error('E: Hash Sum mismatch')], [subprocess.TimeoutExpired('apt-get', 420)], [error(upstream), error('E: Hash Sum mismatch')]]
        with tempfile.TemporaryDirectory() as directory, patch('prepare_browser_archive.datetime') as clock:
            clock.now.return_value = instant
            root = Path(directory)
            config = root / 'apt.conf.d' / '99identity-browser-indexes'
            config.parent.mkdir()
            path = root / 'sources.list'
            original = 'deb mirror+file:/etc/apt/apt-mirrors.txt noble main\r\n'
            path.write_bytes(original.encode())
            second = root / 'sources.list.d' / 'ubuntu.sources'
            second.parent.mkdir()
            second.write_text(hosted)
            for failures in cases:
                with self.subTest(failures=len(failures)), patch('prepare_browser_archive.subprocess.run', side_effect=failures) as execute:
                    with redirect_stderr(StringIO()), self.assertRaises(subprocess.SubprocessError):
                        prepare(root)
                    self.assertEqual(len(failures), execute.call_count)
                    self.assertEqual(original.encode(), path.read_bytes())
                    self.assertEqual(hosted, second.read_text())
                    self.assertFalse(config.exists())

    def test_Given_native_index_settings_When_preparing_Then_only_optional_targets_are_disabled(self):
        """Install persistently before refreshing, preserve existing identical bytes and reject conflicts."""
        with tempfile.TemporaryDirectory() as directory, patch('prepare_browser_archive.subprocess.run') as execute:
            root = Path(directory)
            config = root / 'apt.conf.d' / '99identity-browser-indexes'
            config.parent.mkdir()
            source = root / 'sources.list'
            source.write_text('deb https://archive.ubuntu.com/ubuntu noble main\n')
            settings = ('Acquire::IndexTargets::deb::Translations::DefaultEnabled "false";\n'
                        'Acquire::IndexTargets::deb::CNF::DefaultEnabled "false";\n')
            execute.side_effect = lambda *args, **kwargs: self.assertEqual(settings, config.read_text())
            prepare(root)
            prepare(root)
            self.assertEqual(1, execute.call_count)

            original = 'deb http://azure.archive.ubuntu.com/ubuntu noble main\n'
            source.write_text(original)
            execute.reset_mock()
            execute.side_effect = subprocess.TimeoutExpired('apt-get', 420)
            with self.assertRaises(subprocess.TimeoutExpired):
                prepare(root)
            self.assertEqual(settings, config.read_text())
            self.assertEqual(original, source.read_text())
            config.unlink()
            with self.assertRaises(subprocess.TimeoutExpired):
                prepare(root)
            self.assertFalse(config.exists())
            self.assertEqual(original, source.read_text())

            config.write_text('preexisting setting')
            execute.reset_mock()
            with self.assertRaises(ValueError):
                prepare(root)
            self.assertEqual('preexisting setting', config.read_text())
            config.unlink()
            config.symlink_to(source)
            with self.assertRaises(ValueError):
                prepare(root)
            self.assertEqual(original, source.read_text())
            execute.assert_not_called()

    def test_Given_workflow_When_provisioning_Then_selection_precedes_each_first_apt_command(self):
        """Allow setup headroom only in browser jobs and check the original execution deadlines separately."""
        workflow = (ROOT / '.github/workflows/verify.yml').read_text()
        jobs = dict(re.findall(r'(?ms)^  ([a-z][a-z-]*):\n(.*?)(?=^  [a-z][a-z-]*:\n|\Z)', workflow))
        selected = {name for name, body in jobs.items() if 'sudo python3 scripts/prepare_browser_archive.py' in body}
        self.assertEqual({'verify', 'browser', 'contrast-experiment', 'contracts'}, selected)
        # Native image and package preparation can consume most of a cold hosted job.
        limits = {
            'verify': ("${{ (matrix.apphost_group == 'LocalDemo' || startsWith(matrix.apphost_group, 'Sample')) && 40 || 20 }}", 20, ['Test with child-process coverage']),
            'browser': ('40', 20, ['Test native window lifecycle with child-process coverage', 'Test with child-process coverage']),
            'contrast-experiment': ('40', 20, ['Compare bounded synthetic scanner and page lifecycles']),
            'contracts': ("${{ matrix.partition == 'core' && 15 || 35 }}", 15, ['Verify isolated contract evidence and coverage']),
        }
        for name, (job_limit, test_limit, steps) in limits.items():
            body = jobs[name]
            self.assertIn(f'\n    timeout-minutes: {job_limit}\n', body)
            for step in steps:
                self.assertIn(f'      - name: {step}\n        timeout-minutes: {test_limit}\n', body)
            self.assertEqual(1, body.count('sudo python3 scripts/prepare_browser_archive.py'))
            setup = body.index('sudo python3 scripts/prepare_browser_archive.py')
            first = min(match.start() for match in re.finditer(r'apt-get install|dotnet run --project tests/tooling/IdentityPlatform.BrowserInstaller', body))
            self.assertLess(setup, first)
            self.assertIn('--no-build -- install --with-deps ', body)
        self.assertIn('python3 scripts/test_prepare_browser_archive.py', jobs['supply-chain'])
        with patch('prepare_browser_archive.platform.freedesktop_os_release', return_value={'ID': 'debian', 'VERSION_ID': '12'}), patch('prepare_browser_archive.prepare') as execute:
            with self.assertRaises(ValueError):
                main()
            execute.assert_not_called()


if __name__ == '__main__':
    run(11)
