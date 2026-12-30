import gzip
import hashlib
import io
import copy
import json
from pathlib import Path
import tempfile
import unittest
import zipfile
from unittest.mock import patch
import check_contract_supply_chain as guard


class ContractSupplyChainTests(unittest.TestCase):
    def test_generator_gate_binds_adapted_bytes_versions_and_archive(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            parser = 'node_modules/openapi-typescript/node_modules/@redocly/openapi-core'
            target = parser + '/lib/utils.js'
            before, after = 'const minimatch = require("minimatch");', 'const { minimatch } = require("minimatch");'
            original, adapted = (before + '\n'), (after + '\n')
            review = {'schemaVersion': 2, 'target': target, 'parserVersion': '1.34.23',
                      'generatorVersion': '7.13.0', 'matcherVersion': '11.0.31', 'yamlVersion': '4.3.3',
                      'upstreamIntegrity': 'sha512-synthetic', 'before': before,
                      'adapterSha256': hashlib.sha256(adapted.encode()).hexdigest(),
                      'originalSha256': hashlib.sha256(original.encode()).hexdigest(),
                      'patchedSha256': hashlib.sha256(adapted.encode()).hexdigest()}
            versions = {parser: '1.34.23', 'node_modules/openapi-typescript': '7.13.0', 'node_modules/minimatch': '11.0.31',
                        'node_modules/openapi-typescript/node_modules/js-yaml': '4.3.3'}
            lock = {'packages': {location: {'version': version, 'integrity': 'sha512-synthetic'} for location, version in versions.items()}}
            def write(source=adapted, candidate=None, policy=None, installed=None):
                for location, version in versions.items():
                    folder = root / location
                    folder.mkdir(parents=True, exist_ok=True)
                    (folder / 'package.json').write_text(json.dumps({'version': (installed or {}).get(location, version)}))
                (root / 'tooling').mkdir(exist_ok=True)
                (root / 'tooling/generator-header-matcher.cjs').write_text(adapted)
                (root / target).parent.mkdir(parents=True, exist_ok=True)
                (root / target).write_text(source)
                (root / 'package-lock.json').write_text(json.dumps(candidate or lock))
                (root / 'generator-compatibility.json').write_text(json.dumps(policy or review))
            write()
            guard.require_generator_compatibility(root, root)
            for source in [original, adapted + '// unrelated change', adapted * 2]:
                write(source=source)
                with self.assertRaises(ValueError): guard.require_generator_compatibility(root, root)
            for location in versions:
                changed = copy.deepcopy(lock)
                changed['packages'][location]['version'] = '0.0.0'
                write(candidate=changed)
                with self.assertRaises(ValueError): guard.require_generator_compatibility(root, root)
                write(installed={location: '0.0.0'})
                with self.assertRaises(ValueError): guard.require_generator_compatibility(root, root)
            changed = copy.deepcopy(lock)
            changed['packages'][parser]['integrity'] = 'sha512-substituted'
            write(candidate=changed)
            with self.assertRaises(ValueError): guard.require_generator_compatibility(root, root)
            write()
            (root / 'tooling/generator-header-matcher.cjs').write_text('changed')
            with self.assertRaises(ValueError): guard.require_generator_compatibility(root, root)
            write(policy=dict(review, originalSha256='0' * 64))
            with self.assertRaises(ValueError): guard.require_generator_compatibility(root, root)

    def test_normal_gate_rejects_missing_adaptation_before_advisory_acceptance(self):
        with patch.object(guard, 'install_cancellation_handler'), patch.object(guard, 'inventory_toolchain', return_value=[]), \
                patch.object(guard, 'require_generator_compatibility', side_effect=ValueError('missing adaptation')) as adaptation, \
                patch.object(guard, 'verify_renderers') as renderers, patch.object(guard, 'check_viewer_advisories') as viewers, \
                patch.object(guard, 'execute') as execute:
            with self.assertRaisesRegex(ValueError, 'missing adaptation'): guard.main()
            adaptation.assert_called_once_with()
            renderers.assert_not_called()
            viewers.assert_not_called()
            execute.assert_not_called()

    def test_candidate_scan_rejects_unreviewed_changed_duplicate_and_malformed_findings(self):
        reviewed = {'example': [{'id': 1, 'severity': 'high', 'url': 'https://github.com/advisories/synthetic'}]}
        guard.require_reviewed_advisories(reviewed, reviewed)
        guard.require_reviewed_advisories({}, reviewed)
        for current in [[], {'example': []}, {'example': {}}, {'example': [None]},
                        {'example': [{'id': '1'}]}, {'example': [{'id': 2}]},
                        {'example': [dict(reviewed['example'][0], severity='critical')]},
                        {'example': reviewed['example'] * 2}, {'substitute': reviewed['example']}]:
            with self.assertRaises(ValueError): guard.require_reviewed_advisories(current, reviewed)

    def test_selected_request_covers_every_inventory_version_once(self):
        expected = {'example': {'1.2.0', '1.2.1'}}
        guard.require_advisory_packages({'example': ['1.2.1', '1.2.0']}, expected)
        for actual in [{}, [], {'example': []}, {'example': ['1.2.0']}, {'example': ['1.2.0', '1.2.0']},
                       {'example': ['1.2.0', '2.0.0']}, {'missing': ['1.2.0', '1.2.1']}, {'example': ['1.2.0', 2]}]:
            with self.subTest(actual=actual), self.assertRaises(ValueError):
                guard.require_advisory_packages(actual, expected)

    def test_every_delivered_package_has_its_reviewed_notice_bytes(self):
        required = {('npm', 'one', '1.0'), ('nuget', 'Two', '2.0')}
        notice = b'Fixture notice.'
        sha = hashlib.sha256(notice).hexdigest()
        header = b'Section SHA256 ' + sha.encode() + b'\n' + b'=' * 72 + b'\n'
        section = {'sectionSha256': sha, 'sectionBytes': len(notice)}
        records = [{'type': kind, 'name': name, 'version': version, 'sections': [section]} for kind, name, version in required]
        manifest = {'packageRecords': records, 'uniqueNoticeSections': 1}
        bundle = header + notice
        guard.require_notices(manifest, bundle, required)
        for changed in [records[:1], records * 2, [*records, dict(records[0], version='obsolete')], [dict(records[0], version='1.1'), records[1]],
                        [dict(records[0], sections=[]), records[1]]]:
            with self.assertRaises(ValueError): guard.require_notices(dict(manifest, packageRecords=changed), bundle, required)
        for changed in [bundle * 2, notice, bundle[:-1], bundle[:-1] + b'?']:
            with self.assertRaises(ValueError): guard.require_notices(manifest, changed, required)

    def test_live_advisory_query_uses_selected_versions_and_preserves_historical_bindings(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            vendor = root / 'vendor'
            vendor.mkdir()
            old_request = vendor / 'viewer-advisory-request.json'
            old_response = vendor / 'viewer-advisory-response.json'
            old_request.write_text('{"example":["1.0.0"]}')
            old_response.write_text('{"example":[{"id":1}]}')
            (root / 'viewer-review.json').write_text(json.dumps({'configurationHashes': {}, 'scope': 'fixture',
                'requestSha256': guard.digest(old_request), 'responseSha256': guard.digest(old_response)}))
            current = vendor / 'selected-request.json'
            reviewed = vendor / 'selected-response.json'
            current.write_text('{"example":["1.1.0"]}')
            reviewed.write_text('{}')
            assessment = {'advisoryRequest': {'path': current.name, 'sha256': guard.digest(current)},
                'advisoryResponse': {'path': reviewed.name, 'sha256': guard.digest(reviewed)}, 'inventoryComplete': True,
                'protectedProfileAcceptance': 'fixture', 'externalRelease': {'status': 'outside fixture'}}
            with patch.object(guard, 'POLICY', root), patch.object(guard.urllib.request, 'urlopen', return_value=io.BytesIO(b'{}')) as fetch:
                result = guard.check_viewer_advisories(assessment, vendor)
                self.assertEqual(current.read_bytes(), fetch.call_args.args[0].data)
                self.assertEqual({}, result['advisories'])
                self.assertEqual(assessment['externalRelease'], result['externalRelease'])
                reviewed.write_text(old_response.read_text())
                with self.assertRaisesRegex(ValueError, 'evidence differs'): guard.check_viewer_advisories(assessment, vendor)
                reviewed.write_text('{}')
                old_response.write_text('{}')
                with self.assertRaisesRegex(ValueError, 'advisory evidence changed'): guard.check_viewer_advisories(assessment, vendor)
                fetch.assert_called_once()

    def test_scalar_parser_requires_the_fixed_graph_including_the_preprocessor(self):
        graph = 'scalar-wrapper/graph.json.gz'
        original = guard.POLICY / 'vendor'
        inputs = json.loads((original / 'scalar219-parse5811-inventory.json').read_bytes())['rebuildEvidence']
        data = json.loads(gzip.decompress((original / graph).read_bytes()))
        modules = [item['name'] for item in data['modules']]
        fixed = next(name for name in modules if name.endswith('/parse5/dist/tokenizer/preprocessor.js'))
        stale = fixed.replace('8.1.1', '7.3.0')
        packages = {'parse5': ['8.1.1'], 'entities': ['9.0.0']}
        with tempfile.TemporaryDirectory() as directory:
            vendor = Path(directory)
            path = vendor / graph
            path.parent.mkdir()
            inventory = {'advisoryPackages': packages}
            for missing in [graph, 'scalar-wrapper/build.py', 'scalar-wrapper/Wrapper.csproj.in']:
                inventory['rebuildEvidence'] = [item for item in inputs if item['path'] != missing]
                with self.assertRaisesRegex(ValueError, 'Missing Scalar rebuild'):
                    guard.require_scalar_parser(original, inventory)
            for changes in [[], modules + [stale], [stale if m == fixed else m for m in modules],
                            [m.replace('preprocessor.js', 'other.js') for m in modules],
                            [m.replace('entities@9.0.0', 'entities@6.0.1') for m in modules], modules]:
                path.write_bytes(gzip.compress(json.dumps({'modules': [{'name': m} for m in changes]}).encode()))
                inventory['rebuildEvidence'] = [item for item in inputs if item['path'] != graph]
                inventory['rebuildEvidence'].append({'path': graph, 'sha256': guard.digest(path)})
                if changes == modules:
                    inventory['advisoryPackages'] = dict(packages, parse5=['7.3.0'])
                with self.assertRaisesRegex(ValueError, 'Scalar'):
                    guard.require_scalar_parser(vendor, inventory)

    def test_swagger_yaml_requires_the_fixed_emitted_source_and_matching_bundle(self):
        vendor = guard.POLICY / 'vendor'
        inventory = json.loads((vendor / 'swagger5341-yaml433-inventory.json').read_bytes())
        guard.require_swagger_yaml(vendor, inventory)
        for field in ('lockPath', 'version', 'lockIntegrity', 'installedIntegrity', 'sourceInputFiles', 'sourceInputSetSha256'):
            changed = copy.deepcopy(inventory)
            next(item for item in changed['components'] if item['name'] == 'js-yaml')[field] = '4.3.2'
            with self.assertRaisesRegex(ValueError, 'Swagger YAML'):
                guard.require_swagger_yaml(vendor, changed)
        for invalid in [dict(inventory, rebuildEvidence=[]), dict(inventory, advisoryPackages={'js-yaml': ['4.3.2']}),
                        dict(inventory, components=inventory['components'] * 2), dict(inventory, deliveredResources=[]),
                        dict(inventory, deliveredResources=[dict(item, sha256='0' * 64) for item in inventory['deliveredResources']])]:
            with self.assertRaisesRegex(ValueError, 'Swagger YAML'):
                guard.require_swagger_yaml(vendor, invalid)

    def test_swagger_receipt_must_identify_both_changed_inputs_even_after_rehashing(self):
        original = guard.POLICY / 'vendor'
        inventory = json.loads((original / 'swagger5341-yaml433-inventory.json').read_bytes())
        with tempfile.TemporaryDirectory() as temp:
            vendor = Path(temp)
            for item in inventory['rebuildEvidence']:
                if item['path'].endswith(('/build-receipt.json', '/yaml.patch')):
                    path = vendor / item['path']
                    path.parent.mkdir(exist_ok=True)
                    path.write_bytes((original / item['path']).read_bytes())
                    if path.name == 'build-receipt.json':
                        receipt = json.loads(path.read_bytes())
                        receipt['verification']['bundleChangedInputFiles'].remove('node_modules/js-yaml/dist/js-yaml.mjs')
                        path.write_text(json.dumps(receipt))
                        item['sha256'] = guard.digest(path)
            with self.assertRaisesRegex(ValueError, 'Unexpected Swagger YAML'):
                guard.require_swagger_yaml(vendor, inventory)

    def test_selected_gate_binds_bytes_reached_by_both_renderer_packages(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            vendor = root / 'vendor'
            vendor.mkdir()
            cache = root / 'nuget'
            def reviewed(name, data):
                path = vendor / name
                path.write_text(data)
                return {'path': name, 'sha256': guard.digest(path)}
            selected = {'inventoryComplete': True, 'renderers': {}, 'notices': {}}
            notice = 'fixture notice'
            sha = hashlib.sha256(notice.encode()).hexdigest()
            section = {'sectionSha256': sha, 'sectionBytes': len(notice)}
            selected['notices']['bundle'] = reviewed('notices.txt', 'Section SHA256 ' + sha + '\n' + '=' * 72 + '\n' + notice)
            bff = root / 'src/backend/IdentityPlatform.Admin.Bff/IdentityPlatform.Admin.Bff.csproj'
            bff.parent.mkdir(parents=True)
            project_xml = ('<Project><Content Include="../../../vendor/notices.txt" Link="third-party-notices/viewers.txt" '
                       'CopyToOutputDirectory="PreserveNewest" CopyToPublishDirectory="PreserveNewest" /></Project>')
            bff.write_text(project_xml)
            request = {'example': ['1.0.0'], 'parse5': ['8.1.1'], 'entities': ['9.0.0'], 'js-yaml': ['4.3.3']}
            selected['advisoryRequest'] = reviewed('request.json', json.dumps(request))
            packages = {'scalar': 'IdentityPlatform.Vendor.Scalar', 'swagger': 'IdentityPlatform.Vendor.SwaggerUI'}
            identities = [*(('npm', name, versions[0]) for name, versions in request.items()), *(('nuget', name, '1.0') for name in packages.values())]
            notices = [{'type': kind, 'name': name, 'version': version, 'sections': [section]} for kind, name, version in identities]
            manifest = {'bundleSha256': selected['notices']['bundle']['sha256'], 'packageRecords': notices, 'uniqueNoticeSections': 1}
            selected['notices']['manifest'] = reviewed('notices.json', json.dumps(manifest))
            (root / 'Directory.Packages.props').write_text('<Project>' + ''.join(
                f'<PackageVersion Include="{name}" Version="1.0" />' for name in packages.values()) + '</Project>')
            (root / 'viewer-review.json').write_text('{"selectedPackagesAssessment":"vendor/selected.json"}')
            path = vendor / 'selected.json'
            for key, name in packages.items():
                (vendor / (key + '.json')).write_text('{"notices":[]}')
                assembly_name = 'Scalar.AspNetCore' if key == 'scalar' else 'Swashbuckle.AspNetCore.SwaggerUI'
                dll = f'lib/net10.0/{assembly_name}.dll'
                installed = cache / name.lower() / '1.0'
                (installed / dll).parent.mkdir(parents=True)
                (installed / dll).write_bytes(name.encode())
                archive = installed / (name.lower() + '.1.0.nupkg')
                with zipfile.ZipFile(archive, 'w') as content:
                    content.write(installed / dll, dll)
                packages_in_viewer = {pkg: versions for pkg, versions in request.items() if pkg != 'js-yaml'} if key == 'scalar' else {}
                components = [{'type': 'npm', 'name': pkg, 'version': versions[0]} for pkg, versions in packages_in_viewer.items()]
                components.append({'type': 'nuget', 'name': name, 'version': '1.0'})
                vendor_archive = vendor / archive.name
                vendor_archive.write_bytes(archive.read_bytes())
                inventory = {'inventoryComplete': True, 'components': components, 'advisoryPackages': packages_in_viewer,
                             'localPackage': {'path': archive.name, 'sha256': guard.digest(vendor_archive)},
                             'rebuildEvidence': [reviewed('source-receipt.json', 'fixture')]}
                original = guard.POLICY / 'vendor'
                if key == 'scalar':
                    inputs = json.loads((original / 'scalar219-parse5811-inventory.json').read_bytes())['rebuildEvidence']
                else:
                    swagger = json.loads((original / 'swagger5341-yaml433-inventory.json').read_bytes())
                    inputs = [item for item in swagger['rebuildEvidence'] if item['path'].startswith('swagger5341-dompurify351/')]
                    inventory['deliveredResources'] = swagger['deliveredResources']
                    components.insert(0, next(item for item in swagger['components'] if item['name'] == 'js-yaml'))
                    packages_in_viewer['js-yaml'] = ['4.3.3']
                for item in inputs:
                    target = vendor / item['path']
                    target.parent.mkdir(exist_ok=True)
                    target.write_bytes((original / item['path']).read_bytes())
                inventory['rebuildEvidence'].extend(inputs)
                selected['renderers'][key] = {'packageId': name, 'version': '1.0', 'archiveSha256': guard.digest(archive),
                    'assemblyPath': dll, 'assemblySha256': guard.digest(installed / dll),
                    'inventory': reviewed(key + '-inventory.json', json.dumps(inventory)),
                    'resources': inventory.get('deliveredResources', [])}
            with patch.object(guard, 'POLICY', root), patch.object(guard, 'ROOT', root), patch.dict(guard.os.environ, NUGET_PACKAGES=str(cache)):
                path.write_text(json.dumps(selected))
                self.assertEqual((selected, vendor), guard.verify_renderers())
                changed = copy.deepcopy(selected)
                changed['renderers']['swagger']['resources'][0]['sha256'] = '0' * 64
                path.write_text(json.dumps(changed))
                with self.assertRaisesRegex(ValueError, 'Swagger delivered resources'):
                    guard.verify_renderers()
                path.write_text(json.dumps(selected))
                bff.write_text(project_xml.replace('CopyToPublishDirectory="PreserveNewest"', 'CopyToPublishDirectory="Never"'))
                with self.assertRaisesRegex(ValueError, 'must ship the selected'): guard.verify_renderers()
                bff.write_text(project_xml)
                for binding in ['version', 'assemblyPath', 'packageId', 'archiveSha256', 'assemblySha256']:
                    changed = copy.deepcopy(selected)
                    changed['renderers']['scalar'][binding] = 'unreviewed'
                    path.write_text(json.dumps(changed))
                    with self.subTest(binding=binding), self.assertRaises(ValueError):
                        guard.verify_renderers()
                for invalid in [dict(inventory, inventoryComplete=False), dict(inventory, components=inventory['components'][:1])]:
                    changed = copy.deepcopy(selected)
                    changed['renderers']['swagger']['inventory'] = reviewed('unqualified.json', json.dumps(invalid))
                    path.write_text(json.dumps(changed))
                    with self.assertRaisesRegex(ValueError, 'component inventory is incomplete'): guard.verify_renderers()
                for changed in [dict(selected, inventoryComplete=False), dict(selected, renderers={})]:
                    path.write_text(json.dumps(changed))
                    with self.assertRaises(ValueError): guard.verify_renderers()
                changed = dict(selected, advisoryRequest=reviewed('replacement.json', '{}'))
                path.write_text(json.dumps(changed))
                with self.assertRaises(ValueError): guard.verify_renderers()
                path.write_text(json.dumps(selected))
                (vendor / 'source-receipt.json').write_text('altered rebuild source')
                with self.assertRaisesRegex(ValueError, 'evidence differs'): guard.verify_renderers()
                (vendor / 'source-receipt.json').write_text('fixture')
                (installed / dll).write_bytes(b'unreviewed installed assembly')
                with self.assertRaisesRegex(ValueError, 'Installed renderer assembly'): guard.verify_renderers()
                (installed / dll).write_bytes(name.encode())
                (vendor / 'notices.txt').write_text('changed notice')
                with self.assertRaisesRegex(ValueError, 'evidence differs'): guard.verify_renderers()

    def test_new_upstream_nuget_advisory_is_detected_under_the_local_package_identity(self):
        package = 'IdentityPlatform.Vendor.SwaggerUI'
        upstream = 'Swashbuckle.AspNetCore.SwaggerUI'
        known = {'url': 'https://example.test/old', 'versions': '(, 1.0)'}
        scalar = 'IdentityPlatform.Vendor.Scalar'
        receipt = {'selectedPackages': {package: 'local', scalar: 'local'},
                   'upstreamPackages': {upstream: '11.0.1', 'Scalar.AspNetCore': '2.19.0'},
                   'pages': [{'selectedPackageEntries': {upstream.lower(): [known]}}]}
        index = [{'@name': 'base', '@id': guard.NUGET_VULNERABILITY_PAGES + 'test'}]
        with tempfile.TemporaryDirectory() as directory:
            directory = Path(directory)
            path = directory / 'review.json'
            path.write_text(json.dumps(receipt))
            assessment = {'renderers': {'swagger': {'packageId': package, 'version': 'local'},
                                        'scalar': {'packageId': scalar, 'version': 'local'}},
                          'nugetAdvisoryAssessment': {'path': path.name, 'sha256': guard.digest(path)}}
            with patch.object(guard, 'fetch_nuget_json', side_effect=[index, {upstream.lower(): [known]}]):
                self.assertEqual(index, guard.check_nuget_advisories(assessment, directory)['index'])
            for responses in [[[]], [[dict(index[0], **{'@id': 'https://example.test/invalid'})]],
                              [index, []], [index, {upstream.lower(): [dict(known, versions='(, 12.0)')]}],
                              [index, {package.lower(): [known]}], [index, {'scalar.aspnetcore': [known]}],
                              [index, {scalar.lower(): [known]}]]:
                with self.subTest(responses=responses), patch.object(guard, 'fetch_nuget_json', side_effect=responses):
                    with self.assertRaises(ValueError):
                        guard.check_nuget_advisories(assessment, directory)


    def test_lock_installed_identity_license_integrity_and_registry_cannot_drift(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            package = root / 'node_modules/alias'
            package.mkdir(parents=True)
            item = {'name': '@example/actual', 'version': '1.0.0', 'license': 'MIT', 'integrity': 'sha512-synthetic', 'resolved': 'https://registry.npmjs.org/example.tgz'}
            def write(changed=None, installed=None, stale=False):
                candidate = dict(item, **(changed or {}))
                (root / 'package-lock.json').write_text(json.dumps({'packages': {'': {}, 'node_modules/alias': candidate}}))
                review = {'lockSha256': 'stale' if stale else hashlib.sha256((root / 'package-lock.json').read_bytes()).hexdigest(), 'allowedExpressions': ['MIT']}
                (root / 'npm-review.json').write_text(json.dumps(review))
                (package / 'package.json').write_text(json.dumps(installed or item))
            with patch.object(guard, 'PACKAGE', root), patch.object(guard, 'POLICY', root):
                write()
                self.assertEqual('@example/actual', guard.inventory_toolchain()[0]['name'])
                for change in [{'license': 'Unknown'}, {'integrity': ''}, {'resolved': 'https://other.invalid/a.tgz'}, {'version': '2.0.0'}]:
                    write(change)
                    with self.assertRaises(ValueError): guard.inventory_toolchain()
                write(stale=True)
                with self.assertRaises(ValueError): guard.inventory_toolchain()
                write(installed=dict(item, name='alias'))
                with self.assertRaises(ValueError): guard.inventory_toolchain()
                write(); (package / 'package.json').unlink()
                with self.assertRaises(ValueError): guard.inventory_toolchain()


if __name__ == '__main__':
    unittest.main()
