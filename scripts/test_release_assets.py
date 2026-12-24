"""Check the real packaged UI and negative copies without executing packaged code."""
from hashlib import sha256
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from control_runner import run
from product_release import assets, publish


class ReleaseAssetTests(unittest.TestCase):
    """Exercise the metadata reader and the pre-promotion decision separately."""

    def setUp(self):
        self.work = Path(self.enterContext(TemporaryDirectory()))
        self.bff = HOSTS / "bff/IdentityPlatform.Admin.Bff.dll"

    def test_Given_modified_embedded_bytes_When_inspected_Then_only_that_asset_changes(self):
        css = (publish.ROOT / "src/frontend/IdentityPlatform.Admin.Ui/generated/app.css").read_bytes()
        binary = self.bff.read_bytes()
        self.assertEqual(1, binary.count(css))
        changed = self.work / "candidate.dll"
        changed.write_bytes(binary.replace(css, b"!" + css[1:]))
        before, after = assets.inspect([self.bff, changed])
        name = "IdentityPlatform.Admin.Ui.app.css"
        self.assertEqual(sha256(css).hexdigest(), before[name])
        self.assertEqual([name], [key for key in before if before[key] != after[key]])

    def test_Given_truncated_image_When_inspected_Then_no_partial_report_is_accepted(self):
        broken = self.work / "truncated.dll"
        broken.write_bytes(self.bff.read_bytes()[:100])
        with self.assertRaises(subprocess.CalledProcessError):
            assets.inspect([self.bff, broken])

    def test_Given_drifted_vendor_When_verified_Then_package_is_rejected_before_inspection(self):
        folder = self.work / "bff"
        folder.mkdir()
        (folder / "Scalar.AspNetCore.dll").write_bytes(self.bff.read_bytes())
        with patch.object(assets, "expected", return_value=[]), patch.object(assets, "inspect") as reader:
            with self.assertRaises(ValueError):
                assets.verify(publish.ROOT, self.work)
            reader.assert_not_called()

    def test_Given_drifted_source_or_extra_entry_When_compared_Then_resource_equality_is_required(self):
        actual = assets.inspect([HOSTS / role / file for role, file in (
            ("issuer", "IdentityPlatform.AuthServer.dll"), ("bff", self.bff.name),
            ("bff", "Scalar.AspNetCore.dll"), ("bff", "Swashbuckle.AspNetCore.SwaggerUI.dll"))])
        self.assertEqual([12, 14, 3, 4], list(map(len, actual)))
        for change in ({}, {"unknown": "unexpected"}, {"IdentityPlatform.Admin.Ui.app.js": "different"}):
            expected = [actual[0], {**actual[1], **change}]
            with patch.object(assets, "expected", return_value=expected), patch.object(assets, "inspect", return_value=actual):
                if change:
                    with self.assertRaises(ValueError):
                        assets.verify(publish.ROOT, HOSTS)
                else:
                    assets.verify(publish.ROOT, HOSTS)


if __name__ == "__main__":
    HOSTS = Path(sys.argv.pop(1))
    run(4)
