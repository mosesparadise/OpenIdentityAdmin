"""Exercise package copying and substitution independently of the release builder."""
from hashlib import sha256
import json
import os
from pathlib import Path
import shutil
from tempfile import TemporaryDirectory
import unittest

from control_runner import run
from product_release import manifest

SOURCE = "af" * 20


class ReleaseManifestTests(unittest.TestCase):
    """The release, including its own manifest, cannot supply its own trust decision."""

    def setUp(self):
        self.parent = Path(self.enterContext(TemporaryDirectory()))
        self.root = self.parent / "package"
        for role, name in manifest.HOSTS.items():
            directory = self.root / role
            directory.mkdir(parents=True)
            (directory / (name + ".dll")).write_bytes(b"assembly")
        self.extra = self.root / "api" / "configuration.json"
        self.extra.write_bytes(b"planned")
        self.digest = manifest.create(self.root, SOURCE)
        self.report = self.root / "release.json"

    def reject(self):
        with self.assertRaises((ValueError, OSError)):
            manifest.verify(self.root, SOURCE, self.digest)

    def test_Given_fresh_copy_When_verified_Then_rename_is_allowed_but_revision_and_digest_must_match(self):
        copy = shutil.copytree(self.root, self.parent / "copy")
        self.assertEqual(sha256(self.report.read_bytes()).hexdigest(), self.digest)
        self.assertEqual(SOURCE, json.loads(self.report.read_bytes())["revision"])
        manifest.verify(copy, SOURCE, self.digest)
        for revision, digest in ((SOURCE, ""), (SOURCE[:8], self.digest), ("1" * 40, self.digest), (SOURCE, "b" * 64)):
            with self.assertRaises(ValueError):
                manifest.verify(copy, revision, digest)

    def test_Given_replaced_bytes_When_report_also_changes_Then_prior_digest_still_blocks_substitution(self):
        self.extra.write_bytes(b"changed")
        self.reject()
        self.report.unlink()
        self.reject()
        self.assertNotEqual(self.digest, manifest.create(self.root, SOURCE))
        self.reject()

    def test_Given_untrusted_manifest_When_paths_are_injected_Then_report_must_equal_canonical_bytes(self):
        old = self.report.read_bytes()
        for forged in (old + b" ", old.replace(b"api/configuration.json", b"../../private"),
                       old.replace(b'"format":1', b'"format":1,"format":1')):
            self.report.write_bytes(forged)
            self.reject()

    def test_Given_changed_tree_When_names_or_empty_directories_differ_Then_copy_fails(self):
        self.extra.rename(self.extra.with_suffix(".txt"))
        self.reject()
        self.extra.with_suffix(".txt").rename(self.extra)
        (self.root / "issuer/empty").mkdir()
        self.reject()

    def test_Given_aliased_or_special_file_When_verifying_Then_do_not_follow_or_wait(self):
        outside = self.parent / "outside"
        self.extra.rename(outside)
        self.extra.symlink_to(outside)
        self.reject()
        self.extra.unlink()
        os.link(outside, self.extra)
        self.reject()
        self.extra.unlink()
        os.mkfifo(self.extra)
        self.reject()

    def test_Given_linked_directory_or_report_When_contents_are_identical_Then_alias_is_rejected(self):
        for item in (self.root / "api", self.root / "issuer", self.report, self.root):
            alias = self.parent / "alias"
            item.rename(alias)
            item.symlink_to(alias)
            self.reject()
            item.unlink()
            alias.rename(item)


if __name__ == "__main__":
    run(6)
