"""Check private provenance with distinct source, build, release and statement anchors."""
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from control_runner import run
from product_release import external, provenance as p
from test_release_sbom import fixture, REVISION

TOOLS = dict(dotnet='10.0.405', docker='28.4.0', buildx='0.31.0', python='3.12.1')
MATERIALS = [{'uri': 'git+https://example.test/product@' + REVISION, 'digest': {'gitCommit': REVISION}}]


def prepare(folder):
    root = folder / 'hosts'
    for role, name in p.HOSTS.items():
        (root / role).mkdir(parents=True)
        (root / role / (name + '.dll')).write_bytes(b'synthetic output')
    digest = p.manifest.create(root, REVISION)
    reports = fixture()
    for key, report in reports.items():
        if key != 'javascript':
            report['digest' if key == 'images' else 'release'] = digest
        p.managed.write(folder / f'product-{key}.json', report)
    bill = p.sbom.build(reports)
    p.managed.write(folder / p.BILL, bill)
    with patch.object(p, 'start', return_value=(REVISION, TOOLS)):
        statement = p.create(root, REVISION, digest, reports, bill, TOOLS)
    return root, digest, statement


class ProvenanceTests(unittest.TestCase):
    def setUp(self):
        self.folder = Path(self.enterContext(TemporaryDirectory()))

    def candidate(self):
        self.materials = self.enterContext(patch.object(p, 'materials', return_value=MATERIALS))
        self.root, self.digest, self.statement = prepare(self.folder)
        self.path = self.folder / p.STATEMENT

    def verify(self):
        return p.verify(self.root, REVISION, self.digest, self.statement)

    def test_Given_TrustedInputs_When_Assembled_Then_CheckAllSubjectsAndMaterials(self):
        self.candidate()
        self.assertEqual(self.statement, self.verify())
        doc = p.read(self.path)
        self.assertEqual('https://in-toto.io/Statement/v1', doc['_type'])
        self.assertEqual('https://slsa.dev/provenance/v1', doc['predicateType'])
        self.assertEqual(MATERIALS, doc['predicate']['buildDefinition']['resolvedDependencies'])
        expected = {'hosts/release.json', 'product.cdx.json', *('docker-config/' + k for k in p.HOSTS)}
        expected.update('product-' + k + '.json' for k in
                        ('managed', 'images', 'browser', 'system', 'external', 'javascript', 'licenses'))
        self.assertEqual(expected, {row['name'] for row in doc['subject']})
        self.assertEqual(14, len(doc['subject']))
        self.assertEqual(self.statement, p.manifest.file_digest(self.path))

    def test_Given_SubstitutedToolVersion_When_Reconciled_Then_RequireIndependentDigest(self):
        self.candidate()
        doc = p.read(self.path)
        doc['predicate']['runDetails']['builder']['version']['dotnet'] = '10.0.101'
        self.path.write_bytes(p.managed.encode(doc))
        with self.assertRaises(ValueError):
            self.verify()

    def test_Given_SwappedSubject_When_Reconstructed_Then_RejectEvenWithUpdatedDigest(self):
        self.candidate()
        doc = p.read(self.path)
        item = next(row for row in doc['subject'] if row['name'] == 'product.cdx.json')
        self.assertNotEqual(item['digest']['sha256'], '0'*64)
        item['digest']['sha256'] = '0'*64
        self.path.write_bytes(p.managed.encode(doc))
        self.statement = p.sha256(doc)
        with self.assertRaises(ValueError):
            self.verify()

    def test_Given_ChangedMaterialsOrRelease_When_Reconciled_Then_Reject(self):
        self.candidate()
        self.materials.return_value = []
        with self.assertRaises(ValueError):
            self.verify()
        self.materials.return_value = MATERIALS
        (self.root / 'worker/extra').write_bytes(b'surprise')
        with self.assertRaises(ValueError):
            self.verify()

    def test_Given_ReformattedOrLinkedReport_When_Loaded_Then_Reject(self):
        self.candidate()
        bill = self.folder / p.BILL
        bill.write_bytes(b' ' + bill.read_bytes())
        with self.assertRaises(ValueError):
            self.verify()
        bill.unlink()
        bill.symlink_to(self.path)
        with self.assertRaises(ValueError):
            self.verify()

    def test_Given_ToolOrRevisionDrift_When_Finalized_Then_StopBeforeWriting(self):
        for actual in [(REVISION, {**TOOLS, 'docker': '28.1.0'}), ('f'*40, TOOLS)]:
            with patch.object(p, 'start', return_value=actual), self.assertRaises(ValueError):
                p.create(self.folder / 'hosts', REVISION, 'b'*64, {}, {}, TOOLS)
        self.assertFalse((self.folder / p.STATEMENT).exists())

    def test_Given_ToolOutputs_When_Recorded_Then_KeepOnlyValidatedVersions(self):
        buildx = 'github.com/docker/buildx v0.31.0 example'
        with patch.object(p.platform, 'python_version', return_value='3.12.1'), \
                patch.object(subprocess, 'check_output', side_effect=[buildx, '10.0.405', '28.4.0']):
            self.assertEqual(TOOLS, p.tools())
        for values in (['other v0.31.0', '10.0.405', '28.4.0'], [buildx, '9.0.100', '28.4.0'],
                       [buildx, '10.0.405', 'unexpected output']):
            with patch.object(subprocess, 'check_output', side_effect=values), self.assertRaises(ValueError):
                p.tools()

    def test_Given_ChangedOrUntrackedBuilder_When_Observed_Then_Stop(self):
        def git(*args):
            subprocess.run(['git', '-c', 'user.email=test@example.test', '-c', 'user.name=Fixture', *args],
                           cwd=self.folder, check=True, stdout=subprocess.DEVNULL)
        git('init', '-q')
        scripts = self.folder / 'scripts'
        scripts.mkdir()
        file = scripts / 'prepare_release.py'
        file.write_text('# reviewed')
        git('add', 'scripts')
        git('commit', '-qm', 'fixture')
        with patch.object(p.publish, 'ROOT', self.folder), patch.object(p, 'tools', return_value=TOOLS):
            self.assertEqual(TOOLS, p.start()[1])
            file.write_text('# changed')
            with self.assertRaises(ValueError):
                p.start()
            file.write_text('# reviewed')
            (scripts / 'unexpected.py').write_text('# extra')
            with self.assertRaises(ValueError):
                p.start()

    def test_Given_RealRevision_When_MaterialsDerived_Then_RequirePinsAndLocks(self):
        commit = p.publish.revision()
        reports = fixture()
        reports['external'] = external.inventory(commit, 'a'*64)
        reports['system']['base'] = p.inspect_images.PIN['base']
        for name, path in [('ui', 'admin-ui'), ('contracts', 'contracts')]:
            lock = p.read(p.publish.ROOT / 'eng' / path / 'npm-review.json')['lockSha256']
            reports['javascript']['projects'][name] = {'lockSha256': lock}
        observed = p.materials(commit, reports)
        self.assertEqual(commit, observed[0]['digest']['gitCommit'])
        self.assertEqual(3, sum(r.get('uri', '').startswith('oci://') for r in observed))
        self.assertEqual(2, sum(r.get('name', '').endswith('package-lock.json') for r in observed))
        reports['javascript']['projects']['ui']['lockSha256'] = '0'*64
        with self.assertRaises(ValueError):
            p.materials(commit, reports)


if __name__ == '__main__':
    run(9)
