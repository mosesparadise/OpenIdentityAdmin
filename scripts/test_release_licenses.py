"""Reconcile archive license bytes, notice sections and the SBOM without invoking any external service."""
import hashlib
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
import zipfile

from control_runner import run
from product_release import licenses, sbom
from test_release_sbom import fixture


class LicenseTests(unittest.TestCase):
    def setUp(self):
        self.cache = Path(self.enterContext(TemporaryDirectory()))
        self.policy = {'reviewedExceptions': {}, 'allowedExpressions': ['MIT']}
        self.key = 'Demo/1.0.0'

    def archive(self, declaration='MIT', kind='expression', content=b'synthetic license', name='Demo'):
        path = self.cache / 'demo/1.0.0/demo.1.0.0.nupkg'
        path.parent.mkdir(parents=True, exist_ok=True)
        with zipfile.ZipFile(path, 'w') as package:
            package.writestr('Demo.nuspec', f'<package><metadata><id>{name}</id><version>1.0.0</version>'
                             f'<license type="{kind}">{declaration}</license></metadata></package>')
            package.writestr('notices/NOTICE.txt', b'synthetic notice')
            if kind == 'file':
                package.writestr(declaration, content)
        return hashlib.sha512(path.read_bytes()).hexdigest()

    def test_Given_DeclaredExpression_When_Archived_Then_IndexNoticeDigest(self):
        data = licenses.nuget(self.key, self.archive(), self.policy, self.cache)
        self.assertEqual('MIT', data['license'])
        self.assertEqual('permission-and-copyright', data['obligation'])
        self.assertEqual({'notices/NOTICE.txt': hashlib.sha256(b'synthetic notice').hexdigest()},
                         data['archiveNoticeCandidates'])

    def test_Given_ReviewedFile_When_Collected_Then_PreserveDecisionAndVerifyBytes(self):
        digest = hashlib.sha256(b'synthetic license').hexdigest()
        self.policy['reviewedExceptions'][self.key] = dict(sha256=digest, file='TERMS', disposition='BSD review')
        archive = self.archive('TERMS', 'file')
        data = licenses.nuget(self.key, archive, self.policy, self.cache)
        self.assertEqual(digest, data['fileSha256'])
        self.assertEqual('BSD review', data['review'])
        self.assertIsNone(data['license'])
        for file, content in [('TERMS', b'changed'), ('DIFFERENT', b'synthetic license')]:
            with self.assertRaises(ValueError):
                licenses.nuget(self.key, self.archive(file, 'file', content), self.policy, self.cache)

    def test_Given_WrongIdentityOrUnreviewedTerms_When_Checked_Then_Reject(self):
        for args in (dict(name='Other'), dict(declaration='other'), dict(declaration='terms', kind='file')):
            with self.assertRaises(ValueError):
                licenses.nuget(self.key, self.archive(**args), self.policy, self.cache)
        self.archive()
        with self.assertRaises(ValueError):
            licenses.nuget(self.key, 'e'*128, self.policy, self.cache)

    def test_Given_TestOnlyAccessibilityEngine_When_Shipped_Then_Reject(self):
        self.archive(name='Deque.AxeCore.Commons')
        with zipfile.ZipFile(self.cache / 'demo/1.0.0/demo.1.0.0.nupkg') as package, self.assertRaises(ValueError):
            licenses.terms('Deque.AxeCore.Commons/1.0.0', package, self.policy)

    def test_Given_OnePackageAcrossHosts_When_Merged_Then_KeepAllRolesAndRejectDrift(self):
        def host(digest):
            return {'components': {self.key: dict(kind='nuget', archiveSha512=digest)}}
        archive = self.archive()
        hosts = {'issuer': host(archive), 'api': host(archive)}
        data = licenses.packages(hosts, self.policy, self.cache)
        self.assertEqual(['api', 'issuer'], data[self.key]['hosts'])
        hosts['api'] = host('f'*128)
        with self.assertRaises(ValueError):
            licenses.packages(hosts, self.policy, self.cache)

    def test_Given_MissingOrDuplicateUiText_When_Indexed_Then_Reject(self):
        header = '@sample/package@1.0.0 — MIT\n'
        text = 'Copyright example\nPermission is hereby granted\n'
        self.assertIn('@sample/package@1.0.0', licenses.ui_sections(header + text))
        for value in (header, (header + text)*2, header + 'Copyright only', header.replace('MIT', 'unknown') + text):
            with self.assertRaises(ValueError):
                licenses.ui_sections(value)

    def test_Given_DifferentBuildIdentities_When_Combined_Then_RejectBeforeReadingPackages(self):
        for key in ('system', 'browser', 'javascript'):
            reports = fixture()
            reports[key]['revision'] = 'e'*40
            with self.assertRaises(ValueError):
                licenses.inventory(reports)

    def test_Given_MissingNoticesOrInventedObligations_When_BillBuilt_Then_Reject(self):
        for field, value in [('viewerPackages', {}), ('ui', {}), ('viewerNoticeSha256', 'a'*64)]:
            reports = fixture()
            reports['licenses']['browser'][field] = value
            with self.assertRaises(ValueError):
                sbom.build(reports)
        reports = fixture()
        reports['licenses']['runtimeDocuments'] = {}
        with self.assertRaises(ValueError):
            sbom.build(reports)
        reports = fixture()
        reports['licenses']['nuget']['Wrapper.scalar/1.0.0']['obligation'] = 'none'
        with self.assertRaises(ValueError):
            sbom.build(reports)

    def test_Given_ChangedLicenseCoverage_When_BillBuilt_Then_Reject(self):
        for field, value in (('hosts', []), ('archiveSha512', 'b'*128), ('license', 'other')):
            reports = fixture()
            reports['licenses']['nuget']['Wrapper.scalar/1.0.0'][field] = value
            with self.assertRaises(ValueError):
                sbom.build(reports)
        for field, value in (('osPackagesPending', []), ('redistribution', 'cleared')):
            reports = fixture()
            reports['licenses'][field] = value
            with self.assertRaises(ValueError):
                sbom.build(reports)


if __name__ == '__main__':
    run(9)
