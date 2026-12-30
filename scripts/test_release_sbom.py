"""Independent known-answer and rejection tests for the private release SBOM."""
from copy import deepcopy
import unittest

from control_runner import run
from product_release import licenses, managed, sbom

REVISION, RELEASE = 'a'*40, 'b'*64
HOSTS = {'api': 'IdentityPlatform.Admin.Api', 'issuer': 'IdentityPlatform.AuthServer',
         'bff': 'IdentityPlatform.Admin.Bff', 'worker': 'IdentityPlatform.Worker',
         'migrator': 'IdentityPlatform.Migrator'}


def software():
    hosts, embedded, viewers, notices = {}, {}, {}, []
    for role, name in HOSTS.items():
        root = name + '/1.0.0'
        main = dict(kind='project', files={name + '.dll': 'd'*64}, dependsOn=[])
        nodes = {root: main}
        hosts[role] = dict(root=root, components=nodes)
        if role in ('issuer', 'bff'):
            embedded[role + '/' + name + '.dll'] = dict(sha256='d'*64, resources={'style.css': '1'*64})
    bff = hosts['bff']
    for key in ('scalar', 'swagger'):
        dll = {'scalar': 'Scalar.AspNetCore.dll', 'swagger': 'Swashbuckle.AspNetCore.SwaggerUI.dll'}[key]
        wrapper = 'Wrapper.' + key + '/1.0.0'
        bff['components'][bff['root']]['dependsOn'].append(wrapper)
        bff['components'][wrapper] = dict(kind='nuget', archiveSha512='e'*128, dependsOn=[],
                                          files={dll: '2'*64})
        packages = [dict(type='nuget', name='Wrapper.' + key, version='1.0.0'),
                    dict(type='npm', name='@sample/' + key, version='1.2.3')]
        notices.extend(dict(row, chosenLicense='MIT') for row in packages)
        viewers[key] = dict(wrapper=wrapper, assembly='bff/' + dll, sha256='2'*64, packages=packages,
                            resources=[dict(name=key + '.js', encodedSha256='3'*64)])
    resources = embedded['bff/IdentityPlatform.Admin.Bff.dll']['resources']
    resources['IdentityPlatform.Admin.Ui.notices.txt'] = 'a'*64
    resources.update({'IdentityPlatform.Admin.Ui.app.js': '4'*64, 'IdentityPlatform.Admin.Ui.app.css': '5'*64})
    return hosts, dict(hosts=embedded, viewers=viewers, notices=dict(path='viewers.txt', sha256='6'*64, packages=notices))


def fixture():
    common = dict(schema=1, revision=REVISION, release=RELEASE)
    hosts, browser = software()
    images = {role: 'sha256:' + str(i)*64 for i, role in enumerate(HOSTS)}
    system = dict(os=dict(name='ubuntu', version='24.04', codename='noble'),
                  packages={'libc6': dict(version='1:2.3+1', architecture='amd64')},
                  frameworks={'Microsoft.NETCore.App': '10.0.16', 'Microsoft.AspNetCore.App': '10.0.16'},
                  files={path: {'sha256': '7'*64} for path in ('dotnet', 'LICENSE.txt', 'ThirdPartyNotices.txt')})
    packages = {'node_modules/' + name: dict(name=name, version='1.2.3', sha512='8'*128, license='MIT',
                                            usage=usage, links={})
                for name, usage in [('react', 'browser-script'), ('css', 'browser-css'), ('build', 'toolchain')]}
    terms = {row['wrapper']: dict(license='MIT', archiveSha512='e'*128, hosts=['bff'],
                                  obligation='permission-and-copyright') for row in browser['viewers'].values()}
    notices = {i['type'] + ':' + i['name'] + '@' + i['version']: 'MIT' for i in browser['notices']['packages']}
    web = dict(viewerNoticeSha256='6'*64, viewerPackages=notices, uiNoticeSha256='a'*64,
               ui={name + '@1.2.3': {'license': 'MIT', 'textSha256': '3'*64} for name in ('react', 'css')})
    return {'managed': dict(common, hosts=hosts), 'browser': dict(common, **browser),
            'licenses': dict(common, nuget=terms, redistribution='unassessed', osPackagesPending=['libc6'],
                             obligations=licenses.OBLIGATIONS, browser=web,
                             runtimeDocuments={'LICENSE.txt': '7'*64, 'ThirdPartyNotices.txt': '7'*64}),
            'javascript': dict(schema=1, revision=REVISION, projects={'ui': {'packages': packages}}),
            'images': dict(revision=REVISION, digest=RELEASE, images=images),
            'system': dict(common, base='example@sha256:' + '9'*64, platform='linux/amd64', images=dict(images),
                           system=system),
            'external': dict(common, components={k: {'status': 'missing'} for k in sbom.external.ROLES})}


class SbomTests(unittest.TestCase):
    def setUp(self):
        self.inputs = fixture()
        self.bill = sbom.build(self.inputs)

    def test_Given_CompleteReports_When_Rendered_Then_TraceDependenciesAndVersions(self):
        bill = self.bill
        self.assertEqual(('CycloneDX', '1.6', 1), (bill['bomFormat'], bill['specVersion'], bill['version']))
        nodes = {item['bom-ref']: item for item in bill['components']}
        edges = {item['ref']: item['dependsOn'] for item in bill['dependencies']}
        self.assertEqual(set(HOSTS), set(edges['release']))
        self.assertEqual('incomplete', bill['compositions'][0]['aggregate'])
        self.assertIn('pkg:deb/ubuntu/libc6@1%3A2.3%2B1?arch=amd64&distro=noble', edges['os'])
        self.assertIn('scalar:pkg:npm/%40sample/scalar@1.2.3', edges['bff:Wrapper.scalar/1.0.0'])
        for name in ('scalar', 'swagger'):
            self.assertEqual([{'license': {'name': 'MIT'}}], nodes['bff:Wrapper.' + name + '/1.0.0']['licenses'])
        self.assertIn('pkg:npm/react@1.2.3', edges['bff:IdentityPlatform.Admin.Ui.app.js'])
        self.assertEqual([{'alg': 'SHA-512', 'content': '8'*128}], nodes['pkg:npm/react@1.2.3']['hashes'])
        self.assertNotIn('pkg:npm/build@1.2.3', nodes)
        self.assertEqual(set(nodes) | {'release'}, edges.keys())

    def test_Given_SharedNpmName_When_Indexed_Then_PreserveProvenanceAndRuntimeEdges(self):
        items = self.inputs['javascript']['projects']['ui']['packages']
        child = 'node_modules/@sample/scalar'
        items[child] = dict(items['node_modules/react'], name='@sample/scalar')
        self.inputs['licenses']['browser']['ui']['@sample/scalar@1.2.3'] = {'license': 'MIT', 'textSha256': '3'*64}
        items['node_modules/react']['links'] = {'dependencies': [child, 'node_modules/build']}
        bill = sbom.build(self.inputs)
        nodes = {i['bom-ref']: i for i in bill['components']}
        ref = 'pkg:npm/%40sample/scalar@1.2.3'
        self.assertNotIn('hashes', nodes['scalar:' + ref])
        self.assertIn('hashes', nodes[ref])
        edge = next(i for i in bill['dependencies'] if i['ref'] == 'pkg:npm/react@1.2.3')
        self.assertEqual([ref], edge['dependsOn'])

    def test_Given_PlusInDebianName_When_Identified_Then_EncodePurl(self):
        items = self.inputs['system']['system']['packages']
        items['libstdc++6'] = items.pop('libc6')
        self.inputs['licenses']['osPackagesPending'] = ['libstdc++6']
        bill = sbom.build(self.inputs)
        row = next(i for i in bill['components'] if i['name'] == 'libstdc++6')
        self.assertIn('/libstdc%2B%2B6@', row['purl'])

    def test_Given_ReorderedInputs_When_Rebuilt_Then_ProduceIdenticalBytes(self):
        reordered = dict(reversed(self.inputs.items()))
        reordered['managed']['hosts'] = dict(reversed(reordered['managed']['hosts'].items()))
        self.assertEqual(managed.encode(self.bill), managed.encode(sbom.build(reordered)))
        sbom.verify(self.bill, reordered)

    def test_Given_InconsistentReports_When_Assembled_Then_Reject(self):
        for report, key in [('browser', 'revision'), ('system', 'images'), ('external', 'components'),
                            ('managed', 'release'), ('javascript', 'revision')]:
            inputs = deepcopy(self.inputs)
            inputs[report][key] = {}
            with self.assertRaises(ValueError):
                sbom.build(inputs)

    def test_Given_UnknownOrDuplicateReference_When_Validated_Then_Reject(self):
        for collection in ('components', 'dependencies'):
            changed = deepcopy(self.bill)
            changed[collection].append(changed[collection][0])
            with self.assertRaises(ValueError):
                sbom.validate(changed)
        self.bill['dependencies'][0]['dependsOn'] = ['absent']
        with self.assertRaises(ValueError):
            sbom.validate(self.bill)

    def test_Given_OrphanOrRemovedEdge_When_Checked_Then_Reject(self):
        root = next(edge for edge in self.bill['dependencies'] if edge['ref'] == 'release')
        root['dependsOn'].remove('api')
        with self.assertRaises(ValueError):
            sbom.validate(self.bill)

    def test_Given_DifferentBinaryOrUnsupportedClaim_When_Reconciled_Then_Reject(self):
        for change in ({'components': []}, {'serialNumber': 'untrusted'}, {'version': True}, {'compositions': []}):
            with self.assertRaises(ValueError):
                sbom.verify({**self.bill, **change}, self.inputs)
        self.inputs['browser']['hosts']['issuer/IdentityPlatform.AuthServer.dll']['sha256'] = '0'*64
        with self.assertRaises(ValueError):
            sbom.build(self.inputs)

    def test_Given_WrapperDriftOrBooleanVersion_When_Validated_Then_Reject(self):
        with self.assertRaises(ValueError):
            sbom.validate({**self.bill, 'version': True})
        for key, value in [('assembly', 'bff/other.dll'), ('sha256', '0'*64)]:
            inputs = deepcopy(self.inputs)
            inputs['browser']['viewers']['scalar'][key] = value
            with self.assertRaises(ValueError):
                sbom.build(inputs)

    def test_Given_ChangedToolOnlyReport_When_Verified_Then_RejectStaleMetadata(self):
        packages = self.inputs['javascript']['projects']['ui']['packages']
        packages['node_modules/build']['version'] = '3.0.0'
        with self.assertRaises(ValueError):
            sbom.verify(self.bill, self.inputs)


if __name__ == '__main__':
    run(10)
