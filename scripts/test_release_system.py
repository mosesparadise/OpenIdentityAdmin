"""Offline Ubuntu, runtime and five-image inventory regression controls."""
from io import BytesIO
from pathlib import Path
import subprocess
import sys
import tarfile
import unittest
from tempfile import TemporaryFile
from unittest.mock import patch

from control_runner import run
from product_release import inspect_images as audit, system

RELEASE = b'ID=ubuntu\nVERSION_ID="24.04"\nVERSION_CODENAME=noble\n'
STATUS = (b'Package: sample\nVersion: 1:7.1-1ubuntu2.3\nArchitecture: amd64\nStatus: install ok installed\n'
          b'Conffiles:\n /etc/example abc\nDescription: Sample\n continuation\n')
FILES = ['dotnet', 'ThirdPartyNotices.txt', 'LICENSE.txt', 'host/fxr/10.0.16/libhostfxr.so',
         'shared/Microsoft.AspNetCore.App/10.0.16/Microsoft.AspNetCore.App.deps.json',
         'shared/Microsoft.NETCore.App/10.0.16/Microsoft.NETCore.App.deps.json']


def archive(names, data=b'example', kind=tarfile.REGTYPE, mode=0o644, uid=0):
    stream = BytesIO()
    with tarfile.open(fileobj=stream, mode='w') as tar:
        for name in names:
            item = tarfile.TarInfo(name)
            item.size, item.mode, item.uid, item.type = len(data), mode, uid, kind
            tar.addfile(item, BytesIO(data))
    stream.seek(0)
    return stream


def framework(names=FILES, **kwargs):
    return archive(['dotnet/' + name for name in names], **kwargs)


class SystemTests(unittest.TestCase):
    def setUp(self):
        self.files = FILES
        self.calls = []
        self.receipt = {'revision': 'a'*40, 'digest': 'b'*64,
                        'images': {k: 'sha256:' + str(i)*64 for i, k in enumerate(audit.HOSTS)}}

    def command(self, *args, stdout, cap):
        self.assertGreater(cap, 0)
        self.calls.append(args)
        streams = {'id:/usr/lib/os-release': archive(['os-release'], RELEASE),
                   'id:/var/lib/dpkg/status': archive(['status'], STATUS),
                   'id:/usr/share/dotnet': framework(self.files)}
        stdout.write(streams[args[2]].read())

    def test_Given_ValidMetadata_When_Parsed_Then_KeepExactPackageVersion(self):
        result = system.collect(self.command, 'id', audit.PIN)
        self.assertEqual('ubuntu', result['os']['name'])
        self.assertEqual({'sample': {'architecture': 'amd64', 'version': '1:7.1-1ubuntu2.3'}}, result['packages'])
        self.assertEqual(set(FILES), result['files'].keys())
        self.assertEqual(3, len(self.calls))
        self.assertTrue(all(call[:2] == ('cp', '--archive') and call[3:] == ('-',) for call in self.calls))

    def test_Given_WrongReleaseOrDuplicateField_When_Parsed_Then_Reject(self):
        for data in (RELEASE + b'ID=ubuntu\n', RELEASE.replace(b'24.04', b'22.04'), RELEASE.replace(b'noble', b'other')):
            with self.assertRaises(ValueError):
                system.distribution(data, audit.PIN)

    def test_Given_MalformedOrAmbiguousPackage_When_Parsed_Then_Reject(self):
        for data in (b'', STATUS + b'\n' + STATUS, STATUS + b'Version: 2\n', STATUS.replace(b'amd64', b'arm64'),
                     STATUS.replace(b'sample', b'sample\n more'), STATUS.replace(b'Package:', b'Unknown:'),
                     STATUS.replace(b'installed', b'half-installed'), STATUS.replace(b'sample', b'../path')):
            with self.assertRaises(ValueError):
                system.packages(data)

    def test_Given_UnexpectedMetadataEntries_When_Read_Then_Reject(self):
        for source in (archive(['other']), archive(['status']*2), archive(['status'], uid=1),
                       archive(['status'], kind=tarfile.SYMTYPE), archive(['status'], mode=0o666)):
            with self.assertRaises(ValueError):
                system.metadata(source, 'status')

    def test_Given_MissingFrameworkOrHost_When_Collected_Then_Reject(self):
        for name in FILES:
            self.files = [n for n in FILES if n != name]
            with self.assertRaises(ValueError):
                system.collect(self.command, 'id', audit.PIN)

    def test_Given_UnexpectedRuntimeArchive_When_Observed_Then_Reject(self):
        for stream in (framework(FILES*2), framework([*FILES, '../out']), framework(mode=0o777),
                       framework(kind=tarfile.LNKTYPE), framework(uid=1)):
            with self.assertRaises(ValueError):
                system.runtime(stream)
        for limit in ('MAX_FRAMEWORK', 'MAX_ENTRIES'):
            with patch.object(system, limit, 1), self.assertRaises(ValueError):
                system.runtime(framework())

    def test_Given_ChangedFingerprints_When_ComparedWithPin_Then_Reject(self):
        data = system.collect(self.command, 'id', audit.PIN)
        proof = system.fingerprints(data, audit.PIN)
        with patch.object(system, 'read', return_value=proof):
            self.assertEqual(data, system.verify(self.command, 'id', audit.PIN))
        for key in ('base', 'platform', 'osReleaseSha256', 'dpkgStatusSha256', 'runtimeFilesSha256'):
            with patch.object(system, 'read', return_value={**proof, key: 'other'}), self.assertRaises(ValueError):
                system.verify(self.command, 'id', audit.PIN)
        data['files']['dotnet']['sha256'] = 'changed'
        self.assertNotEqual(proof, system.fingerprints(data, audit.PIN))

    def test_Given_OversizeCopy_When_Streaming_Then_CapBeforeParsing(self):
        client = [sys.executable, '-c', 'import sys; sys.stdout.buffer.write(bytes(65536))']
        with patch.object(audit.images, 'DOCKER', client), TemporaryFile() as file:
            with self.assertRaises(subprocess.CalledProcessError):
                audit.command('cp', '--archive', 'id:/app', '-', stdout=file, cap=4096)
            self.assertEqual(4096, file.tell())

    def test_Given_InvalidSystemData_When_Inspected_Then_RemoveContainerAndHideMetadata(self):
        container = 'c'*64
        steps = [subprocess.CompletedProcess([], 0, b'[{}]'), subprocess.CompletedProcess([], 0, container.encode()),
                 None, None]
        with patch.object(audit, 'command', side_effect=steps) as command, patch.object(audit, 'check_config'), \
                patch.object(audit, 'check_archive'), patch.object(system, 'collect', side_effect=KeyError('private')):
            with self.assertRaisesRegex(ValueError, '^Unexpected product image system inventory$'):
                audit.inspect_role(Path('.'), 'api', self.receipt)
            self.assertEqual(('rm', '-v', container), command.call_args.args)
            self.assertEqual(256 * 1024 * 1024, command.call_args_list[2].kwargs['cap'])

    def test_Given_FiveImages_When_Inspected_Then_RequireSharedInventory(self):
        data = system.collect(self.command, 'id', audit.PIN)
        args = (Path('.'), self.receipt['revision'], self.receipt['digest'], self.receipt)
        with patch.object(audit.manifest, 'verify'), patch.object(audit, 'inspect_role', return_value=data) as role:
            report = audit.verify(*args)
            self.assertEqual(self.receipt['images'], report['images'])
            self.assertEqual(data, report['system'])
            self.assertEqual(5, role.call_count)
            role.side_effect = [data]*4 + [{'changed': True}]
            with self.assertRaises(ValueError):
                audit.verify(*args)


if __name__ == '__main__':
    run(10)
