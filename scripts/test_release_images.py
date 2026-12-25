"""Test image build isolation and fail-closed local receipt handling without registry writes."""
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from control_runner import run
from product_release import images, manifest

REVISION = "a1" * 20
BASE = "mcr.microsoft.com/dotnet/aspnet:10.0.16@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7"


class ImageBuildTests(unittest.TestCase):
    """Each Docker call receives just the named payload and a trusted recipe."""

    def setUp(self):
        self.root = Path(self.enterContext(TemporaryDirectory()))
        for role, assembly in manifest.HOSTS.items():
            folder = self.root / role
            (folder / "runtime").mkdir(parents=True)
            binary = folder / (assembly + ".dll")
            binary.write_bytes(role.encode())
            binary.chmod(0o600)
            (folder / "runtime/library.dll").write_bytes(role.encode())
        self.digest = manifest.create(self.root, REVISION)

    def test_Given_private_files_When_building_Then_only_normalized_role_inputs_reach_local_builder(self):
        calls = []

        def inspect(args, *, check, text, stdout, input, timeout):
            self.assertEqual(["docker", "--context", "default", "buildx", "build", "--builder", "default",
                              "--load", "--network=none", "--platform", "linux/amd64", "--iidfile"], args[:-4])
            self.assertEqual(["--file", "-"], args[-3:-1])
            self.assertTrue(check and text and timeout > 0)
            folder = Path(args[-1])
            role = folder.name
            binary = manifest.HOSTS[role] + ".dll"
            self.assertEqual({binary, "runtime"}, {p.name for p in folder.iterdir()})
            self.assertEqual(0o444, (folder / binary).stat().st_mode & 0o777)
            self.assertEqual(0o755, (folder / "runtime").stat().st_mode & 0o777)
            self.assertEqual(role.encode(), (folder / "runtime/library.dll").read_bytes())
            self.assertTrue(input.startswith("FROM " + BASE + "\nWORKDIR /app\nCOPY --chown=0:0 . /app/\n"))
            self.assertIn("\nUSER 1654:1654\n", input)
            self.assertIn('org.openidentity.release="' + self.digest + '"', input)
            self.assertEqual(["dotnet", binary], json.loads(input.split("ENTRYPOINT ")[1]))
            self.assertNotIn("\nRUN ", input)
            calls.append(folder)
            Path(args[-4]).write_text("sha256:" + str(len(calls)) * 64)
            if len(calls) == 1:
                (self.root / "migrator/runtime/library.dll").write_bytes(b"changed after staging")

        with patch("subprocess.run", side_effect=inspect):
            receipt = images.build(self.root, REVISION, self.digest)
        self.assertEqual({"issuer", "api", "bff", "worker", "migrator"}, set(receipt["images"]))
        self.assertTrue(all(not path.exists() for path in calls))
        self.assertEqual(0o600, (self.root / "issuer/IdentityPlatform.AuthServer.dll").stat().st_mode & 0o777)

    def test_Given_external_builder_override_When_building_Then_reject_before_sending_context(self):
        with patch.dict("os.environ", {"DOCKER_HOST": "tcp://example.invalid"}), patch("subprocess.run") as docker:
            with self.assertRaises(ValueError):
                images.build(self.root, REVISION, self.digest)
            docker.assert_not_called()

    def test_Given_changed_input_When_building_Then_no_daemon_call_is_made(self):
        (self.root / "api/extra").touch()
        with patch("subprocess.run") as docker, self.assertRaises(ValueError):
            images.build(self.root, REVISION, self.digest)
        docker.assert_not_called()

    def test_Given_partial_failure_When_loading_Then_no_following_build_or_complete_result(self):
        for mode in ("timeout", "failed", "missing", "invalid", "duplicate"):
            calls = []

            def inject(args, **kwargs):
                calls.append(args)
                iid = Path(args[-4])
                if len(calls) < 3:
                    iid.write_text("sha256:" + str(len(calls)) * 64)
                elif mode == "timeout":
                    raise subprocess.TimeoutExpired("docker", 300)
                elif mode == "failed":
                    raise subprocess.CalledProcessError(1, "docker")
                elif mode != "missing":
                    iid.write_text("invalid" if mode == "invalid" else "sha256:" + "1" * 64)

            with self.subTest(mode=mode), patch("subprocess.run", side_effect=inject):
                with self.assertRaises((OSError, ValueError, subprocess.SubprocessError)):
                    images.build(self.root, REVISION, self.digest)
                self.assertEqual(3, len(calls))
                self.assertFalse(Path(calls[-1][-1]).exists())


if __name__ == "__main__":
    run(4)
