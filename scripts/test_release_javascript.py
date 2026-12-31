"""Offline cases for locked JavaScript inputs and their distribution scope."""
import base64
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from control_runner import run
from product_release import javascript as js

INTEGRITY = 'sha512-' + base64.b64encode(bytes(range(64))).decode()
POLICY = {'allowedExpressions': ['MIT'], 'lockSha256': 'a'*64}
LIB = 'node_modules/library'
CHILD = 'node_modules/helper'
CSS = 'node_modules/tailwindcss'
NOTICES = 'tailwindcss@1.0.0 — MIT\nlibrary@1.0.0 — MIT\n'


def package(name, version='1.0.0'):
    file = name.split('/')[-1] + '-' + version + '.tgz'
    return {'version': version, 'license': 'MIT', 'integrity': INTEGRITY,
            'resolved': f'https://registry.npmjs.org/{name}/-/{file}'}


class JavascriptTests(unittest.TestCase):
    def setUp(self):
        root = dict(name='@example/client', version='2.0.0', dependencies={'library': '1.0.0'},
                    devDependencies={'tailwindcss': '1.0.0'}, engines={'node': '24.19.0', 'npm': '11.9.0'})
        self.manifest = dict(root, private=True)
        self.packages = {'': root, LIB: dict(package('library'), dependencies={'helper': '^1'}),
                         CHILD: package('helper'), CSS: dict(package('tailwindcss'), dev=True)}
        self.lock = dict(name=root['name'], version=root['version'], packages=self.packages, lockfileVersion=3)

    def graph(self):
        return js.graph(self.manifest, self.lock, POLICY)

    def invalid(self):
        with self.assertRaises((KeyError, ValueError)):
            self.graph()

    def test_Given_ProductionInputs_When_Classified_Then_SeparateBundleFromLock(self):
        graph = self.graph()
        js.shipped(graph, [LIB + '/index.js'], NOTICES)
        items = graph['packages']
        self.assertEqual('browser-script', items[LIB]['usage'])
        self.assertEqual('browser-css', items[CSS]['usage'])
        self.assertEqual('toolchain', items[CHILD]['usage'])
        self.assertEqual([CHILD], items[LIB]['links']['dependencies'])
        self.assertEqual(bytes(range(64)).hex(), items[LIB]['sha512'])

    def test_Given_NestedVersion_When_Requested_Then_PreferNearestResolvedPath(self):
        nested = LIB + '/' + CHILD
        self.packages[nested] = package('helper', '1.1.0')
        self.packages[CSS]['dependencies'] = {'helper': '1.0.0'}
        items = self.graph()['packages']
        self.assertEqual([nested], items[LIB]['links']['dependencies'])
        self.assertEqual([CHILD], items[CSS]['links']['dependencies'])

    def test_Given_ReviewedAlias_When_AlsoUsedAsPeer_Then_PreserveRealName(self):
        self.packages[CHILD] = dict(package('@vendor/real'), name='@vendor/real')
        self.invalid()
        self.packages[LIB]['dependencies'] = {'helper': 'npm:@vendor/real@^1'}
        self.packages[CSS]['peerDependencies'] = {'helper': '^1'}
        self.assertEqual('@vendor/real', self.graph()['packages'][CHILD]['name'])
        self.packages[LIB]['dependencies'] = {'helper': 'npm:@other/real@^1'}
        self.invalid()

    def test_Given_OptionalBundledRange_When_NoIndependentEntry_Then_PreserveRange(self):
        self.packages[CHILD].update(optional=True, dependencies={'embedded': '^2'},
                                    bundleDependencies=['embedded'])
        item = self.graph()['packages'][CHILD]
        self.assertEqual({'embedded': '^2'}, item['bundledRanges'])
        self.assertTrue(item['optional'])
        self.packages[CHILD]['bundleDependencies'] = ['undeclared']
        self.invalid()

    def test_Given_MissingDependencyOrUnreachableEntry_When_Traversed_Then_Reject(self):
        with patch.dict(self.packages):
            del self.packages[CHILD]
            self.invalid()
        self.packages['node_modules/orphan'] = package('orphan')
        self.invalid()

    def test_Given_ChangedManifestOrDirectVersion_When_Locked_Then_Reject(self):
        for key, value in [('name', 'other'), ('private', 1), ('dependencies', {}), ('engines', {})]:
            with patch.dict(self.manifest, {key: value}):
                self.invalid()
        self.packages[LIB].update(package('library', '1.0.1'))
        self.invalid()

    def test_Given_ExtraRootOrTransitivePinDrift_When_Resolved_Then_Reject(self):
        for key in ('workspaces', 'peerDependencies', 'optionalDependencies', 'overrides'):
            with patch.dict(self.manifest, {key: {'library': '1.0.0'}}):
                self.invalid()
        for version in ('200.0.0', 'npm:helper@', 'npm:helper@1.0.1'):
            self.packages[LIB]['dependencies'] = {'helper': version}
            self.invalid()

    def test_Given_ConflictingProjectIdentity_When_Compared_Then_Reject(self):
        projects = {'one': self.graph(), 'two': self.graph()}
        js.consistency(projects)
        for key in ('sha512', 'license'):
            with patch.dict(projects['two']['packages'][CHILD], {key: 'other'}), self.assertRaises(ValueError):
                js.consistency(projects)

    def test_Given_ExtraStylesheetSource_When_Checked_Then_Reject(self):
        css = '\n'.join(js.DIRECTIVES) + '\n'
        for extra in ('@import "extra";', '@plugin "extra";', '@source "other";', 'background:url(x);'):
            for sheet, tokens in ((css + extra, ''), (css, extra), ('', '')):
                with self.assertRaises(ValueError):
                    js.check_styles(sheet, tokens)

    def test_Given_UnknownOverride_When_ComparedWithAdaptation_Then_Reject(self):
        policy = {'parserVersion': '1.0.0', 'matcherVersion': '2.0.0', 'yamlVersion': '4.3.3'}
        manifest = {'overrides': {'openapi-typescript': {'@redocly/openapi-core': {'.': '1.0.0',
                                                                                   'minimatch': '1.0.0'}}}}
        generator = manifest['overrides']['openapi-typescript']
        generator['@redocly/openapi-core']['js-yaml'] = '4.3.3'
        with self.assertRaises(ValueError):
            js.generator_overrides(manifest, policy)
        generator['@redocly/openapi-core']['minimatch'] = '2.0.0'
        edges = js.generator_overrides(manifest, policy)
        self.assertEqual('4.3.3', edges['node_modules/openapi-typescript/node_modules/@redocly/openapi-core', 'js-yaml'])
        generator['@redocly/openapi-core']['js-yaml'] = '4.3.2'
        with self.assertRaises(ValueError):
            js.generator_overrides(manifest, policy)

    def test_Given_UntrustedPackageFields_When_Collected_Then_Reject(self):
        for key, value in [('integrity', 'sha512-YQ=='), ('integrity', INTEGRITY.replace('512', '256')),
                           ('resolved', 'https://registry.npmjs.org/other/-/library-1.0.0.tgz'),
                           ('license', 'unknown'), ('optional', 1), ('link', True)]:
            with self.subTest(key=key), patch.dict(self.packages[CHILD], {key: value}):
                self.invalid()

    def test_Given_InvalidBundleInputs_When_Compared_Then_Reject(self):
        for inputs in ([], ['node_modules/unknown/in.js'], [LIB], [LIB + '/../bad'], [LIB + '/a']*2):
            with self.assertRaises(ValueError):
                js.shipped(self.graph(), inputs, NOTICES)
        for notices in ('', NOTICES*2, NOTICES.replace('MIT', 'ISC'), NOTICES.replace('library', 'lib')):
            with self.assertRaises(ValueError):
                js.shipped(self.graph(), [LIB + '/a'], notices)

    def test_Given_ReviewedCheckout_When_Collected_Then_BothProjectsPresent(self):
        result = js.collect(Path(__file__).resolve().parents[1])
        self.assertEqual({'ui', 'contracts'}, result.keys())
        self.assertTrue(all(item['usage'] == 'toolchain' for item in result['contracts']['packages'].values()))
        shipped = {item['name'] for item in result['ui']['packages'].values() if item['usage'] != 'toolchain'}
        self.assertEqual({'react', 'react-dom', 'scheduler', 'openapi-fetch', '@radix-ui/react-slot',
                          '@radix-ui/react-compose-refs', 'tailwindcss'}, shipped)

    def test_Given_WrongReviewDigest_When_Read_Then_StopBeforeGraph(self):
        with TemporaryDirectory() as directory, patch.object(js.contents, 'read', return_value=POLICY), \
                patch.object(js, 'graph') as graph, self.assertRaises(ValueError):
            root = Path(directory)
            path = root / 'src/frontend/IdentityPlatform.Admin.Ui'
            path.mkdir(parents=True)
            (path / 'package-lock.json').write_text('{}')
            js.collect(root)
        graph.assert_not_called()


if __name__ == '__main__':
    run(14)
