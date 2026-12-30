"""Independent release graph controls. No registry or local package cache required."""
import base64
from contextlib import ExitStack
import hashlib
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
import zipfile
from unittest.mock import patch

import prepare_release
from control_runner import run
from product_release import managed

TARGET = '.NETCoreApp,Version=v10.0'
ROOT = 'Host/1.0.0'
NAME = 'Vendor.Sample'
VERSION = '2.0.0-identityplatform.1'
PACKAGE = NAME + '/' + VERSION
HASH = base64.b64encode(bytes(range(64))).decode()


def sample():
    nodes = {
        ROOT: {'runtime': {'Host.dll': {}}, 'dependencies': {NAME: VERSION}},
        PACKAGE: {'runtime': {'lib/net10.0/Sample.dll': {}},
                  'resources': {'lib/net10.0/fr/Sample.resources.dll': {'locale': 'fr'}},
                  'runtimeTargets': {'runtimes/unix/lib/net10.0/Sample.dll': {'rid': 'unix'}}},
    }
    libs = {ROOT: {'type': 'project', 'sha512': ''}, PACKAGE: {'type': 'package', 'sha512': 'sha512-' + HASH}}
    deps = {'runtimeTarget': {'name': TARGET}, 'targets': {TARGET: nodes}, 'libraries': libs}
    entry = {'type': 'Direct', 'resolved': VERSION, 'contentHash': HASH}
    lock = {'version': 2, 'dependencies': {'net10.0': {NAME: entry, 'BuildOnly': {'type': 'Direct'}}}}
    files = {'Host.dll': 'a'*64, 'Sample.dll': 'b'*64,
             'fr/Sample.resources.dll': 'c'*64, 'runtimes/unix/lib/net10.0/Sample.dll': 'd'*64}
    return deps, lock, files


class ManagedInventoryTests(unittest.TestCase):
    def setUp(self):
        self.deps, self.lock, self.files = sample()
        self.nodes = self.deps['targets'][TARGET]
        self.locked = self.lock['dependencies']['net10.0']

    def graph(self):
        return managed.graph(self.deps, self.lock, 'Host', self.files)

    def invalid(self):
        with self.assertRaises((ValueError, KeyError)):
            self.graph()

    def test_Given_LockedGraph_When_Published_Then_KeepRuntimeScopeAndBinaryDigests(self):
        graph = self.graph()
        self.assertEqual(ROOT, graph['root'])
        self.assertEqual({ROOT, PACKAGE}, set(graph['components']))
        root, package = (graph['components'][key] for key in (ROOT, PACKAGE))
        self.assertEqual([PACKAGE], root['dependsOn'])
        self.assertEqual(bytes(range(64)).hex(), package['nugetContentHash'])
        self.assertEqual({k: v for k, v in self.files.items() if k != 'Host.dll'}, package['files'])

    def test_Given_ChangedLockOrPackage_When_Compared_Then_Reject(self):
        for field, value in [('contentHash', HASH[::-1]), ('resolved', '2.0.0'), ('type', 'Project')]:
            with patch.dict(self.locked[NAME], {field: value}):
                self.invalid()
        self.deps['libraries'][PACKAGE]['sha512'] = 'sha512-YQ=='
        self.locked[NAME]['contentHash'] = 'YQ=='
        self.invalid()
        self.locked.pop(NAME)
        self.invalid()

    def test_Given_ExtraTargetOrMisleadingLibrary_When_Reported_Then_Reject(self):
        with patch.dict(self.deps['targets'], {'other': {}}):
            self.invalid()
        with patch.dict(self.locked, {NAME.lower(): self.locked[NAME]}):
            self.invalid()
        with patch.dict(self.deps['libraries'][PACKAGE], {'type': 'project', 'sha512': ''}):
            self.invalid()
        self.deps['libraries'].pop(PACKAGE)
        self.invalid()

    def test_Given_WrongEdgeOrOrphan_When_Traversed_Then_Reject(self):
        for dependencies in ({}, {NAME: '1.0.0'}, {'Unknown': VERSION}):
            self.nodes[ROOT]['dependencies'] = dependencies
            self.invalid()

    def test_Given_AmbiguousAsset_When_Aggregated_Then_Reject(self):
        for key in ('other/Host.dll', '../Sample.dll', '/absolute.dll', 'a\\Sample.dll'):
            with patch.dict(self.nodes[PACKAGE]['runtime'], {key: {}}):
                self.invalid()
        for key in ('/Sample.dll', '../Sample.dll'):
            self.nodes[PACKAGE]['runtime'] = {key: {}}
            self.invalid()
        self.nodes[PACKAGE]['runtime'] = {'Sample.dll': {}}
        self.nodes[PACKAGE]['unknown'] = {}
        self.invalid()

    def test_Given_MissingOrExtraPayload_When_Indexed_Then_Reject(self):
        with patch.dict(self.files, {'extra.so': 'e'*64}):
            self.invalid()
        for name in list(self.files):
            with patch.dict(self.files):
                del self.files[name]
                self.invalid()

    def test_Given_ReassignedHostAssembly_When_FileSetMatches_Then_Reject(self):
        self.nodes[ROOT]['runtime'] = {'Sample.dll': {}}
        self.nodes[PACKAGE]['runtime'] = {'Host.dll': {}}
        self.invalid()

    def test_Given_ReleaseSubstitution_When_Verified_Then_StopBeforeArchiving(self):
        with patch.object(managed.manifest, 'verify', side_effect=ValueError), \
                patch.object(managed.publish, 'snapshot') as snapshot, self.assertRaises(ValueError):
            managed.inventory(Path('missing'), 'a'*40, 'b'*64)
        snapshot.assert_not_called()

    def test_Given_PrivateSidecar_When_Written_Then_PreserveCanonicalBytesAndRejectOverwrite(self):
        with TemporaryDirectory() as folder:
            path = Path(folder) / 'report'
            expected = b'{"a":1,"b":2}\n'
            self.assertEqual(hashlib.sha256(expected).hexdigest(), managed.write(path, {'b': 2, 'a': 1}))
            self.assertEqual(expected, path.read_bytes())
            self.assertEqual(0, path.stat().st_mode & 0o077)
            with self.assertRaisesRegex(ValueError, '^Private release report unavailable$'):
                managed.write(path, {})
            self.assertEqual(expected, path.read_bytes())

    def test_Given_DuplicateMetadata_When_Read_Then_Reject(self):
        with TemporaryDirectory() as folder:
            path = Path(folder) / 'deps'
            path.write_text('{"same":1,"same":2}')
            with self.assertRaises(ValueError):
                managed.contents.read(path)

    def test_Given_ConnectedButRewiredGraph_When_ComparedWithLock_Then_Reject(self):
        self.nodes['Data/3.0.0'] = {'runtime': {'Data.dll': {}}}
        self.files['Data.dll'] = 'f'*64
        self.deps['libraries']['Data/3.0.0'] = {'type': 'package', 'sha512': 'sha512-' + HASH}
        self.locked['Data'] = dict(self.locked[NAME], type='Transitive', resolved='3.0.0')
        self.nodes[PACKAGE]['dependencies'] = {'Data': '3.0.0'}
        self.invalid()
        self.locked[NAME]['dependencies'] = {'Data': '[2.0.0, )', 'BuildOnly': '1.0.0'}
        self.assertEqual(['Data/3.0.0'], self.graph()['components'][PACKAGE]['dependsOn'])
        self.nodes['Data/3.0.0']['dependencies'] = {NAME: VERSION}
        self.locked['Data']['dependencies'] = {NAME: VERSION}
        self.invalid()

    def test_Given_PackagedDependency_When_ArchiveOrBytesChange_Then_Reject(self):
        with TemporaryDirectory() as folder:
            root = Path(folder)
            package = root / NAME.lower() / VERSION
            package.mkdir(parents=True)
            path = package / (NAME.lower() + '.' + VERSION + '.nupkg')
            asset = 'lib/net10.0/Sample.dll'
            node = {'runtime': {asset: {}}}
            component = {'nugetContentHash': bytes(range(64)).hex(),
                         'files': {'Sample.dll': hashlib.sha256(b'sample').hexdigest()}}
            (root / 'Sample.dll').write_bytes(b'sample')
            metadata = package / '.nupkg.metadata'
            metadata.write_text(json.dumps({'contentHash': HASH}))
            with zipfile.ZipFile(path, 'w') as archive:
                archive.writestr(asset, b'sample')
                archive.writestr('lib/other/Sample.dll', b'others')
            expected = hashlib.sha512(path.read_bytes())
            sha = Path(str(path) + '.sha512')
            sha.write_text(base64.b64encode(expected.digest()).decode())
            self.assertEqual(expected.hexdigest(), managed.archive(PACKAGE, node, component, root, root))
            with self.assertRaises(ValueError):
                managed.archive(PACKAGE, {'runtime': {'lib/other/Sample.dll': {}}}, component, root, root)
            with patch.dict(component, nugetContentHash='0'*128), self.assertRaises(ValueError):
                managed.archive(PACKAGE, node, component, root, root)
            sha.write_text(HASH)
            with self.assertRaises(ValueError):
                managed.archive(PACKAGE, node, component, root, root)

    def test_Given_InvalidMetadata_When_InventoryFails_Then_HideSourceValues(self):
        with patch.object(managed, 'verified_inventory', side_effect=KeyError('private-canary')):
            with self.assertRaisesRegex(ValueError, '^Managed release inventory failed$'):
                managed.inventory(Path('private-canary'), 'a'*40, 'b'*64)

    def test_Given_InconsistentHostsOrManifestDrift_When_Indexing_Then_Stop(self):
        with TemporaryDirectory() as folder, patch.object(managed, 'HOSTS', {'api': 'Host', 'bff': 'Host'}), \
                patch.object(managed.publish, 'snapshot'), patch.object(managed.contents, 'validate'), \
                patch.object(managed.manifest, 'verify') as verify, patch.object(managed, 'archive') as archive, \
                patch.object(managed.contents, 'read', side_effect=[self.deps, self.lock]*2):
            root = Path(folder)
            for role in ('api', 'bff'):
                for name in self.files:
                    path = root / role / name
                    path.parent.mkdir(parents=True, exist_ok=True)
                    path.write_bytes(b'x')
            archive.side_effect = ['a'*128, 'b'*128]
            with self.assertRaises(ValueError):
                managed.inventory(root, 'a'*40, 'c'*64)
            self.assertEqual(2, archive.call_count)
            archive.side_effect = ['a'*128]*2
            verify.side_effect = [None, ValueError()]
            managed.contents.read.side_effect = [self.deps, self.lock]*2
            with self.assertRaises(ValueError):
                managed.inventory(root, 'a'*40, 'c'*64)
            self.assertEqual(3, verify.call_count)

    def test_Given_UnverifiedInventory_When_PreparingRelease_Then_StopBeforeImages(self):
        with patch.object(prepare_release.provenance, 'start', return_value=('a'*40, {})), \
                patch.object(managed.publish, 'publish', return_value=('a'*40, 'b'*64)), \
                patch.object(managed, 'inventory', side_effect=ValueError), \
                patch.object(prepare_release.images, 'build') as build:
            with self.assertRaises(ValueError):
                prepare_release.prepare(Path('candidate'))
            build.assert_not_called()

    def test_Given_SuccessfulRehearsal_When_Completed_Then_RetainExactGraph(self):
        with TemporaryDirectory() as folder, ExitStack() as stack:
            target = Path(folder) / 'hosts'
            stack.enter_context(patch.object(prepare_release.provenance, 'start', return_value=('a'*40, {})))
            record = self.graph()
            stack.enter_context(patch.object(managed.publish, 'publish', return_value=('a'*40, 'b'*64)))
            stack.enter_context(patch.object(prepare_release.javascript, 'inventory', return_value={'ui': 1}))
            resources = stack.enter_context(patch.object(prepare_release.browser, 'inventory', return_value={'bff': 1}))
            stack.enter_context(patch.object(prepare_release.external, 'inventory', return_value={'profiles': 2}))
            stack.enter_context(patch.object(prepare_release.licenses, 'inventory', return_value={'nuget': 3}))
            inventory = stack.enter_context(patch.object(managed, 'inventory', return_value=record))
            stack.enter_context(patch.object(prepare_release.images, 'build', return_value={}))
            stack.enter_context(patch.object(prepare_release.inspect_images, 'verify', return_value={'system': 1}))
            build = stack.enter_context(patch.object(prepare_release.sbom, 'build', return_value={'version': 1}))
            verify = stack.enter_context(patch.object(prepare_release.sbom, 'verify'))
            create = stack.enter_context(patch.object(prepare_release.provenance, 'create', return_value='d'*64))
            stack.enter_context(patch('builtins.print'))
            for module in ('runtime', 'production', 'services', 'installation', 'predecessor'):
                stack.enter_context(patch.object(getattr(prepare_release, module), 'rehearse'))
            self.assertEqual(('a'*40, 'b'*64, 'd'*64), prepare_release.prepare(target))
            inventory.assert_called_once_with(target, 'a'*40, 'b'*64)
            self.assertEqual(record, managed.contents.read(target.parent / 'product-managed.json'))
            self.assertEqual({'ui': 1}, managed.contents.read(target.parent / 'product-javascript.json'))
            resources.assert_called_once_with(target, record)
            self.assertEqual({'bff': 1}, managed.contents.read(target.parent / 'product-browser.json'))
            self.assertEqual({'system': 1}, managed.contents.read(target.parent / 'product-system.json'))
            self.assertEqual({'profiles': 2}, managed.contents.read(target.parent / 'product-external.json'))
            self.assertEqual({'nuget': 3}, managed.contents.read(target.parent / 'product-licenses.json'))
            verify.assert_called_once_with({'version': 1}, build.call_args.args[0])
            create.assert_called_once_with(target, 'a'*40, 'b'*64, build.call_args.args[0], {'version': 1}, {})
            self.assertEqual({'version': 1}, managed.contents.read(target.parent / 'product.cdx.json'))

    def test_Given_ReleasePreparation_When_WorkflowRuns_Then_RequireGraphChecks(self):
        root = managed.publish.ROOT
        workflow = (root / '.github/workflows/verify.yml').read_text()
        job = workflow.split('\n  supply-chain:')[1].split('\n  source-secrets:')[0]
        self.assertIn('run: python3 scripts/test_release_inventory.py', job)
        self.assertIn('run: python3 scripts/rehearse_release.py', job)
        self.assertIn('anchors = prepare_release.prepare(hosts)', (root / 'scripts/rehearse_release.py').read_text())
        source = (root / 'scripts/prepare_release.py').read_text()
        self.assertIn('managed.inventory(destination, revision, digest)', source)


if __name__ == '__main__':
    run(17)
