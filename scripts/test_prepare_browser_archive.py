"""Prove mirror preparation preserves repository trust and fails before partial configuration."""
from pathlib import Path
import re
import subprocess
import tempfile
import unittest
from unittest.mock import patch
from control_runner import run
from prepare_browser_archive import archive_uri, main, prepare, rewrite

ROOT = Path(__file__).resolve().parents[1]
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
        self.assertEqual(expected, rewrite(source, True))
        self.assertEqual(expected, rewrite(expected, True))
        continuation = 'URIs: https://security.ubuntu.com/ubuntu/\r\n http://azure.archive.ubuntu.com/ubuntu\r\n'
        self.assertEqual(continuation.replace('azure.archive.', 'archive.'), rewrite(continuation, True))

    def test_Given_hosted_sources_When_preparing_Then_all_https_mirrors_keep_the_declared_suites(self):
        """Require a single preferred archive, ordered HTTPS fallbacks and unchanged suites and signing options."""
        selector = 'mirror+file:/etc/apt/apt-mirrors.txt'
        managed = 'mirror+file:/etc/apt/identity-browser-mirrors.txt'
        ordinary = SOURCE.replace('http://azure.archive.ubuntu.com/ubuntu/', selector)
        separate = ordinary.replace('Suites: noble noble-updates noble-backports', 'Suites:\n noble-security')
        other = 'Types: deb\nURIs: https://other.example.test/ubuntu/\nSuites: noble-security\n'
        hosted = ordinary + '\n# compare ' + selector + '\n' + separate + '\n' + other
        expected = ordinary.replace(selector, managed) + '\n# compare ' + selector + '\n' + separate.replace(selector, managed) + '\n' + other
        legacy = ('deb [arch=amd64 signed-by=/keyring.gpg] ' + selector + ' noble main\r\n' +
                  'deb-src ' + selector + ' noble-security main # retained\r\n')
        for invalid in [selector + '?x=1', selector + '.other', selector.replace('mirror+file:', 'file:'),
                        selector.replace('/etc/apt/', '/other/')]:
            with self.subTest(uri=invalid), self.assertRaises(ValueError):
                archive_uri(invalid)
        with tempfile.TemporaryDirectory() as directory, patch('prepare_browser_archive.subprocess.run') as execute:
            root = Path(directory)
            (root / 'apt.conf.d').mkdir()
            path = root / 'sources.list.d' / 'ubuntu.sources'
            path.parent.mkdir()
            path.write_text(hosted)
            old = root / 'sources.list'
            old.write_bytes(legacy.encode())
            prepare(root)
            mirror_list = root / 'identity-browser-mirrors.txt'
            self.assertEqual(['https://archive.ubuntu.com/ubuntu/\tpriority:1', 'https://azure.archive.ubuntu.com/ubuntu/\tpriority:2',
                              'https://security.ubuntu.com/ubuntu/\tpriority:3'], mirror_list.read_text().splitlines())
            self.assertEqual(0o644, mirror_list.stat().st_mode & 0o7777)
            self.assertEqual(expected, path.read_text())
            self.assertEqual(legacy.replace(selector, managed).encode(), old.read_bytes())
            for mode in (0o600, 0o666):
                mirror_list.chmod(mode)
                with self.assertRaises(ValueError):
                    prepare(root)
            mirror_list.chmod(0o644)
            prepare(root)
            execute.assert_called_once_with(['apt-get', '--error-on=any', 'update'], check=True, timeout=420)

    def test_Given_complete_hosted_archive_When_preparing_Then_browser_apt_uses_only_signed_Ubuntu_sources(self):
        """Keep vendor repositories intact and outside both updates. Preserve every suite and revert on failure."""
        ordinary = SOURCE.replace('http://azure.archive.ubuntu.com/ubuntu/', 'mirror+file:/etc/apt/apt-mirrors.txt')
        security = ordinary.replace('noble noble-updates noble-backports', 'noble-security')
        complete = ordinary + '\n' + security
        vendor = 'deb [signed-by=/vendor.gpg] https://other.example.test/ubuntu noble main\n'
        settings = ('Dir::Etc::sourcelist "sources.list.d/ubuntu.sources";\n'
                    'Dir::Etc::sourceparts "-";\n')
        with tempfile.TemporaryDirectory() as directory, patch('prepare_browser_archive.subprocess.run') as execute:
            root = Path(directory)
            path = root / 'sources.list.d' / 'ubuntu.sources'
            path.parent.mkdir()
            config = root / 'apt.conf.d' / '99identity-browser-indexes'
            config.parent.mkdir()
            other = path.with_name('vendor.list')
            other.write_text(vendor)
            path.write_text(complete)
            execute.side_effect = subprocess.CalledProcessError(100, 'apt-get')
            with self.assertRaises(subprocess.CalledProcessError):
                prepare(root)
            self.assertFalse(config.exists())
            self.assertEqual(complete, path.read_text())
            self.assertEqual(vendor, other.read_text())
            execute.reset_mock()
            execute.side_effect = lambda *args, **kwargs: self.assertTrue(config.read_text().endswith(settings))
            prepare(root)
            prepare(root)
            execute.assert_called_once_with(['apt-get', '--error-on=any', 'update'], check=True, timeout=420)
            self.assertEqual(complete.replace('apt-mirrors.txt', 'identity-browser-mirrors.txt'), path.read_text())
            self.assertEqual(vendor, other.read_text())

    def test_Given_unrecognized_layout_When_preparing_Then_no_source_file_is_excluded(self):
        """Never isolate an incomplete, mixed, disabled or differently signed Ubuntu source file."""
        ordinary = SOURCE.replace('http://azure.archive.ubuntu.com/ubuntu/', 'mirror+file:/etc/apt/apt-mirrors.txt')
        full = ordinary.replace('noble-backports', 'noble-backports noble-security')
        for source in [ordinary, full.replace('noble-updates', ''), full.replace('ubuntu-archive', 'other'),
                       full + 'Enabled: no\n', full + 'Trusted: yes\n', full.replace('universe', ''),
                       full + '\n' + SOURCE, full + 'Suites: noble\n']:
            with self.subTest(source=source), tempfile.TemporaryDirectory() as directory, patch('prepare_browser_archive.subprocess.run'):
                root = Path(directory)
                (root / 'apt.conf.d').mkdir()
                path = root / 'sources.list.d' / 'ubuntu.sources'
                path.parent.mkdir()
                path.write_text(source)
                prepare(root)
                self.assertNotIn('Dir::Etc', (root / 'apt.conf.d' / '99identity-browser-indexes').read_text())

    def test_Given_hosted_sources_When_the_signed_refresh_fails_Then_original_configuration_is_restored(self):
        """A failed canonical refresh must restore the hosted source bytes and remove only newly created apt settings."""
        with tempfile.TemporaryDirectory() as directory, patch('prepare_browser_archive.subprocess.run') as execute:
            root = Path(directory)
            config = root / 'apt.conf.d' / '99identity-browser-indexes'
            config.parent.mkdir()
            path = root / 'sources.list'
            original = b'deb mirror+file:/etc/apt/apt-mirrors.txt noble-security main\r\n'
            path.write_bytes(original)
            execute.side_effect = subprocess.CalledProcessError(100, 'apt-get')
            with self.assertRaises(subprocess.CalledProcessError):
                prepare(root)
            self.assertEqual(original, path.read_bytes())
            self.assertFalse(config.exists())
            self.assertFalse((root / 'identity-browser-mirrors.txt').exists())
            execute.assert_called_once_with(['apt-get', '--error-on=any', 'update'], check=True, timeout=420)

    def test_Given_existing_mirror_file_When_its_contents_or_target_differ_Then_preparation_stops_before_changes(self):
        """Reject a different mirror list and symbolic redirection before setting up APT."""
        with tempfile.TemporaryDirectory() as directory, patch('prepare_browser_archive.subprocess.run') as execute:
            root = Path(directory)
            (root / 'apt.conf.d').mkdir()
            path = root / 'sources.list'
            source = 'deb mirror+file:/etc/apt/apt-mirrors.txt noble-security main\n'
            path.write_text(source)
            mirrors = root / 'identity-browser-mirrors.txt'
            mirrors.write_text('https://example.test/ubuntu/\n')
            for linked in (False, True):
                if linked:
                    mirrors.unlink()
                    mirrors.symlink_to(path)
                with self.assertRaises(ValueError):
                    prepare(root)
                self.assertEqual(source, path.read_text())
                self.assertFalse(any((root / 'apt.conf.d').iterdir()))
            execute.assert_not_called()

    def test_Given_legacy_sources_When_rewriting_Then_options_and_comments_are_preserved(self):
        """Constrain changes to the URI after the optional apt options, without weakening signed-by."""
        source = ('# deb http://azure.archive.ubuntu.com/ubuntu noble main\n'
                  'deb [arch=amd64 signed-by=/keyring.gpg] http://azure.archive.ubuntu.com/ubuntu noble main\n'
                  'deb-src https://azure.archive.ubuntu.com/ubuntu/ noble-updates universe # retain\n'
                  'deb https://security.ubuntu.com/ubuntu noble-security main\n')
        expected = source.replace('] http://azure.archive.', '] http://archive.')
        expected = expected.replace('deb-src https://azure.archive.', 'deb-src https://archive.')
        self.assertEqual(expected, rewrite(source, False))
        self.assertEqual(expected, rewrite(expected, False))

    def test_Given_ambiguous_regional_references_When_rewriting_Then_preparation_rejects_them(self):
        """No credentials, ports, path/query substitution, lookalike host or misplaced field is accepted."""
        for uri in ['ftp://azure.archive.ubuntu.com/ubuntu', 'http://user@azure.archive.ubuntu.com/ubuntu',
                    'http://azure.archive.ubuntu.com:80/ubuntu', 'http://azure.archive.ubuntu.com/other',
                    'http://azure.archive.ubuntu.com/ubuntu?x=1', 'http://azure.archive.ubuntu.com/ubuntu#x',
                    'http://azure.archive.ubuntu.com.evil/ubuntu', 'http://AZURE.archive.ubuntu.com/ubuntu']:
            with self.subTest(uri=uri), self.assertRaises(ValueError):
                archive_uri(uri)
        for source, deb822 in [('Signed-By: http://azure.archive.ubuntu.com/ubuntu\n', True),
                               (' http://azure.archive.ubuntu.com/ubuntu\n', True),
                               ('URIs: http://azure.archive.ubuntu.com/ubuntu\n', False),
                               ('deb http://other/ubuntu azure.archive.ubuntu.com main\n', False)]:
            with self.subTest(source=source), self.assertRaises(ValueError):
                rewrite(source, deb822)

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
            'verify': ("${{ (matrix.apphost_group == 'LocalDemo' || startsWith(matrix.apphost_group, 'Sample')) && 40 || (matrix.partition == 'administrator' && matrix.story == 'Accounts') && 30 || 20 }}", 20, ['Test with child-process coverage']),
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
    run(13)
