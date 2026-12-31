"""Exercise release preparation against owned fixtures and the CI command contract."""
import json
from pathlib import Path
import subprocess
import tarfile
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from control_runner import run
from product_release import publish

EXPECTED = {
    "issuer": "IdentityPlatform.AuthServer",
    "api": "IdentityPlatform.Admin.Api",
    "bff": "IdentityPlatform.Admin.Bff",
    "worker": "IdentityPlatform.Worker",
    "migrator": "IdentityPlatform.Migrator",
}


def fixture(source, commit):
    """Stand in for the tracked vendor notice without contacting NuGet."""
    notice = source / publish.NOTICE
    notice.parent.mkdir(parents=True)
    notice.write_bytes(b"reviewed attribution")


def compile_fixture(args, *, cwd, check, timeout):
    """Produce the minimum independently named runtime files."""
    if args[1] != "publish":
        return
    role = Path(args[-1])
    role.mkdir()
    for suffix in (".dll", ".deps.json", ".runtimeconfig.json"):
        (role / (EXPECTED[role.name] + suffix)).write_bytes(b"fixture")
    if role.name == "bff":
        (role / "third-party-notices").mkdir()
        (role / "third-party-notices/viewers.txt").write_bytes(b"reviewed attribution")


class PublicationTests(unittest.TestCase):
    """Reject stale inputs and prevent partially visible releases."""

    def setUp(self):
        self.enterContext(patch.object(publish, "revision", return_value="a" * 40))
        self.validation = self.enterContext(patch.object(publish, "validate"))
        self.assets = self.enterContext(patch.object(publish.assets, "verify"))
        owned = TemporaryDirectory()
        self.addCleanup(owned.cleanup)
        self.parent = Path(owned.name)
        self.destination = self.parent / "product"

    def test_Given_reviewed_input_When_published_Then_only_five_locked_release_hosts_appear(self):
        with patch.object(publish, "snapshot", fixture), patch("subprocess.run", side_effect=compile_fixture) as command:
            publish.publish(self.destination)
        self.assertEqual(set(EXPECTED) | {"release.json"}, {p.name for p in self.destination.iterdir()})
        self.assertEqual(10, command.call_count)
        self.validation.assert_called_once()
        self.assets.assert_called_once()
        for index, (role, name) in enumerate(EXPECTED.items()):
            family = "migrations" if role == "migrator" else "backend"
            project = f"src/{family}/{name}/{name}.csproj"
            restore, build = command.call_args_list[index * 2:index * 2 + 2]
            self.assertEqual(["dotnet", "restore", project, "--locked-mode", "--configfile", "NuGet.Config"], restore.args[0])
            self.assertEqual(["dotnet", "publish", project, "--no-restore", "-c", "Release",
                              "--self-contained", "false", "-p:UseAppHost=false"], build.args[0][:9])
            self.assertEqual(role, Path(build.args[0][-1]).name)
            for call in (restore, build):
                self.assertTrue(call.kwargs["check"])
                self.assertGreater(call.kwargs["timeout"], 0)
                self.assertFalse(call.kwargs["cwd"].exists())

    def test_Given_existing_or_dangling_target_When_publishing_Then_nothing_is_replaced(self):
        link = self.parent / "link"
        link.symlink_to(self.destination)
        with patch.object(publish, "snapshot") as snapshot:
            with self.assertRaises(FileExistsError):
                publish.publish(link)
            self.destination.mkdir()
            for target in (link, self.destination):
                with self.assertRaises(FileExistsError):
                    publish.publish(target)
            snapshot.assert_not_called()
            self.assertTrue(link.is_symlink())

    def test_Given_concurrent_destination_When_promoting_Then_empty_directory_survives(self):
        original = publish.build

        def race(source, target):
            original(source, target)
            self.destination.mkdir()

        with patch.object(publish, "snapshot", fixture), patch("subprocess.run", side_effect=compile_fixture), patch.object(publish, "build", race):
            with self.assertRaises(FileExistsError):
                publish.publish(self.destination)
        self.assertEqual([], list(self.destination.iterdir()))
        self.assertEqual([self.destination], list(self.parent.iterdir()))

    def test_Given_failed_tool_When_publishing_Then_stop_and_remove_staging(self):
        for error in (FileNotFoundError(), subprocess.TimeoutExpired("dotnet", 1), subprocess.CalledProcessError(1, "dotnet")):
            with self.subTest(error=type(error)), patch.object(publish, "snapshot", fixture), patch("subprocess.run", side_effect=error) as run_tool:
                with self.assertRaises(type(error)):
                    publish.publish(self.destination)
                self.assertEqual(1, run_tool.call_count)
                self.assertEqual([], list(self.parent.iterdir()))

    def test_Given_false_success_When_output_is_incomplete_Then_no_release_appears(self):
        for suffix in (".deps.json", ".runtimeconfig.json", ".dll"):
            for flaw in ("missing", "empty", "link"):
                def corrupt(args, **kwargs):
                    compile_fixture(args, **kwargs)
                    if args[1] == "publish":
                        entry = Path(args[-1]) / (EXPECTED["issuer"] + suffix)
                        entry.unlink()
                        if flaw == "link":
                            entry.symlink_to(kwargs["cwd"] / publish.NOTICE)
                        if flaw == "empty":
                            entry.touch()
                with self.subTest(suffix=suffix, flaw=flaw), patch.object(publish, "snapshot", fixture), patch("subprocess.run", side_effect=corrupt) as tool:
                    with self.assertRaises(ValueError):
                        publish.publish(self.destination)
                    self.assertEqual(2, tool.call_count)
                    self.assertEqual([], list(self.parent.iterdir()))

    def test_Given_symlink_in_snapshot_When_extracting_Then_reject_before_build(self):
        def archive(*args, stdout, **kwargs):
            with tarfile.open(fileobj=stdout, mode="w") as tar:
                member = tarfile.TarInfo("untrusted")
                member.type = tarfile.SYMTYPE
                member.linkname = "../other"
                tar.addfile(member)
        with patch("subprocess.run", side_effect=archive) as tool:
            with self.assertRaises(ValueError):
                publish.publish(self.destination)
            self.assertEqual(1, tool.call_count)
            self.assertEqual("a" * 40, tool.call_args.args[0][4])

    def test_Given_selected_viewer_notices_When_building_demo_Then_include_the_release_copy(self):
        assessment = publish.ROOT / publish.assets.ASSESSMENT
        notice = json.loads(assessment.read_bytes())["notices"]["bundle"]["path"]
        selected = (assessment.parent / notice).relative_to(publish.ROOT).as_posix()
        self.assertEqual(selected, publish.NOTICE)
        rules = (publish.ROOT / ".dockerignore").read_text().splitlines()
        prefix = "!" + publish.VENDOR + "selected-viewer-notices-"
        self.assertEqual(["!" + selected], [line for line in rules if line.startswith(prefix)])

    def test_Given_workflow_When_full_checks_run_Then_real_publication_is_required(self):
        text = (publish.ROOT / ".github/workflows/verify.yml").read_text()
        job = text.split("\n  supply-chain:")[1].split("\n  source-secrets:")[0]
        self.assertIn("run: python3 scripts/test_release.py", job)
        self.assertIn('run: python3 scripts/rehearse_release.py', job)
        self.assertIn('anchors = prepare_release.prepare(hosts)', (publish.ROOT / 'scripts/rehearse_release.py').read_text())


if __name__ == "__main__":
    run(8)
