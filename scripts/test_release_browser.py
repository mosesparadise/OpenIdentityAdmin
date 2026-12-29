"""Check renderer evidence against actual reviewed records and synthetic substitutions."""
from contextlib import nullcontext
import hashlib
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from control_runner import run
from product_release import assets, browser, publish
from product_release.contents import read


class BrowserTests(unittest.TestCase):
    def setUp(self):
        self.source = publish.ROOT
        path = self.source / assets.ASSESSMENT
        self.directory = path.parent
        self.review = read(path)
        self.out = Path(self.enterContext(TemporaryDirectory()))
        self.notice = self.out / browser.NOTICE
        self.notice.parent.mkdir(parents=True)
        self.notice.write_bytes((self.source / publish.NOTICE).read_bytes())
        self.components = {}
        self.licenses = {}
        for name, record in self.review['renderers'].items():
            file = self.directory / f"{name}-wrapper/feed/{record['packageId']}.{record['version']}.nupkg"
            key = record['packageId'] + '/' + record['version']
            self.components[key] = {'kind': 'nuget', 'archiveSha512': hashlib.sha512(file.read_bytes()).hexdigest(),
                                    'files': {assets.VENDORS[name]: record['assemblySha256']}}

    def viewer(self, key):
        record = self.review['renderers'][key]
        return browser.viewer(self.directory, key, record, self.components, self.licenses)

    def notices(self):
        return browser.notices(self.directory, self.out, self.review['notices'], self.licenses)

    def test_Given_SelectedViewers_When_Indexed_Then_DistinguishPackagedAndDelivered(self):
        for key, count, embedded, served in [('scalar', 186, 3, 3), ('swagger', 117, 4, 2)]:
            report = self.viewer(key)
            self.assertEqual(count, len(report['packages']))
            self.assertEqual(embedded, len(report['resources']))
            self.assertEqual(served, sum('httpPath' in r for r in report['resources']))
        result = self.notices()
        self.assertEqual(303, len(result['packages']))
        self.assertEqual(162, len({h for item in result['packages'] for h in item['sections']}))
        self.assertEqual(hashlib.sha256(self.notice.read_bytes()).hexdigest(), result['sha256'])

    def test_Given_MisboundAssemblyOrArchive_When_Indexed_Then_Reject(self):
        node = self.components[next(k for k in self.components if 'Scalar/' in k)]
        for change in ({'kind': 'project'}, {'archiveSha512': 'a'*128}, {'files': {}}):
            with patch.dict(node, change), self.assertRaises(ValueError):
                self.viewer('scalar')

    def test_Given_ChangedEncodedOrDecodedResource_When_Compared_Then_Reject(self):
        for field in ('bytes', 'sha256', 'encodedSha256'):
            item = self.review['renderers']['scalar']['resources'][0]
            with patch.dict(item, {field: 'changed'}), self.assertRaises(ValueError):
                self.viewer('scalar')
        self.review['renderers']['swagger']['resources'][0]['httpPath'] = '/unexpected'
        with self.assertRaises(ValueError):
            self.viewer('swagger')

    def test_Given_SubstitutedInventory_When_Compared_Then_Reject(self):
        self.review['renderers']['swagger']['inventory'] = self.review['renderers']['scalar']['inventory']
        with self.assertRaises(ValueError):
            self.viewer('swagger')

    def test_Given_SwappedOrMissingRoutes_When_Compared_Then_Reject(self):
        _, left, right = self.review['renderers']['scalar']['resources']
        left['httpPath'], right['httpPath'] = right['httpPath'], left['httpPath']
        with self.assertRaises(ValueError):
            self.viewer('scalar')
        record = self.review['renderers']['swagger']
        inventory = read(self.directory / record['inventory']['path'])
        del inventory['deliveredResources'][0]['httpPath']
        with self.assertRaises(ValueError):
            browser.delivered('swagger', record, inventory)

    def test_Given_UnreviewedLicenseChoice_When_Compared_Then_Reject(self):
        self.viewer('scalar')
        self.viewer('swagger')
        for value in ('', 'unknown'):
            data = read(self.directory / self.review['notices']['manifest']['path'])
            data['packageRecords'][0]['chosenLicense'] = value
            with patch.object(browser, 'read', return_value=data), self.assertRaises(ValueError):
                self.notices()

    def test_Given_MissingViewerOrLicenseDrift_When_Attributed_Then_Reject(self):
        self.viewer('scalar')
        with self.assertRaises(ValueError):
            self.notices()
        self.viewer('swagger')
        self.licenses[next(iter(self.licenses))] = 'changed'
        with self.assertRaises(ValueError):
            self.notices()

    def test_Given_ChangedNoticeBytes_When_Attributed_Then_Reject(self):
        self.viewer('scalar')
        self.viewer('swagger')
        self.notice.write_bytes(b'!' + self.notice.read_bytes()[1:])
        with self.assertRaises(ValueError):
            self.notices()

    def test_Given_EmbeddedUiDrift_When_Compared_Then_Reject(self):
        expected = assets.browser(self.source)
        issuer = {**expected[0], **dict.fromkeys(assets.localization_names(), 'localized')}
        for change in ({'extra': 'unknown'}, {'IdentityPlatform.Admin.Ui.notices.txt': 'changed'}):
            actual = [issuer, {**expected[1], **change}]
            with patch.object(assets, 'compare', return_value=(actual, expected)), self.assertRaises(ValueError):
                browser.embedded(self.source, self.out)
        actual = [{**issuer, 'unknown.resources': 'unexpected'}, expected[1]]
        with patch.object(assets, 'compare', return_value=(actual, expected)), self.assertRaises(ValueError):
            browser.embedded(self.source, self.out)

    def test_Given_ReleaseDriftDuringInspection_When_Finalized_Then_Reject(self):
        managed = {'revision': 'a'*40, 'release': 'b'*64, 'hosts': {'bff': {'components': self.components}}}
        with patch.object(browser, 'TemporaryDirectory', return_value=nullcontext(self.source)), \
                patch.object(publish, 'snapshot'), patch.object(browser, 'embedded', return_value={}), \
                patch.object(browser.manifest, 'verify', side_effect=[None, None, None, ValueError()]) as check:
            result = browser.inventory(self.out, managed)
            self.assertEqual('b'*64, result['release'])
            self.assertEqual({'scalar', 'swagger'}, result['viewers'].keys())
            with self.assertRaisesRegex(ValueError, '^Browser release'):
                browser.inventory(self.out, managed)
            self.assertEqual(4, check.call_count)

    def test_Given_UnknownPublication_When_Indexed_Then_RejectBeforeSnapshot(self):
        with patch.object(publish, 'snapshot') as snapshot, self.assertRaisesRegex(ValueError, '^Browser release'):
            browser.inventory(self.out, {'revision': 'a'*40, 'release': 'b'*64})
        snapshot.assert_not_called()


if __name__ == '__main__':
    run(11)
