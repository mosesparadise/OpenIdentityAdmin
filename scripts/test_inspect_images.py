"""Seed configuration and filesystem drift without running an image."""
from io import BytesIO
from pathlib import Path
import subprocess
import tarfile
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from control_runner import run
from product_release import inspect_images as audit

IDS = {role: "sha256:" + str(index) * 64 for index, role in enumerate(audit.HOSTS, 1)}
RECEIPT = {"images": IDS, "revision": "a" * 40, "digest": "b" * 64}


def image():
    return {
        "Id": IDS["api"], "Os": "linux", "Architecture": "amd64",
        "RootFS": {"Layers": audit.PIN["layers"] + ["work", "payload"]},
        "Config": {
            "User": "1654:1654", "WorkingDir": "/app", "Entrypoint": ["dotnet", "IdentityPlatform.Admin.Api.dll"],
            "Env": audit.PIN["environment"], "Labels": {
                "org.opencontainers.image.version": "24.04",
                "org.opencontainers.image.revision": RECEIPT["revision"],
                "org.opencontainers.image.base.digest": audit.PIN["base"].split("@")[1],
                "org.openidentity.role": "api", "org.openidentity.release": RECEIPT["digest"]}}}


def archive(*, name="app/data", mode=0o444, owner=0, kind=tarfile.REGTYPE, data=b"abc", copies=1):
    output = BytesIO()
    with tarfile.open(fileobj=output, mode="w") as stream:
        root = tarfile.TarInfo("app")
        root.type, root.mode = tarfile.DIRTYPE, 0o755
        stream.addfile(root)
        for _ in range(copies):
            item = tarfile.TarInfo(name)
            item.type, item.mode, item.uid = kind, mode, owner
            item.size = len(data)
            stream.addfile(item, BytesIO(data))
    output.seek(0)
    return output


class InspectionTests(unittest.TestCase):
    def test_Given_changed_execution_policy_When_checked_Then_reject_before_container_creation(self):
        audit.check_config(image(), "api", RECEIPT)
        for field, value in (("User", "0"), ("WorkingDir", "/tmp"), ("Entrypoint", ["sh"]), ("Cmd", ["start"]),
                             ("Env", ["PATH=/tmp"]), ("Labels", {}), ("Volumes", {"/app": {}}),
                             ("OnBuild", ["unexpected"]), ("Healthcheck", {"Test": ["CMD", "sh"]})):
            info = image()
            info["Config"][field] = value
            with self.subTest(field=field), self.assertRaises(ValueError):
                audit.check_config(info, "api", RECEIPT)

    def test_Given_changed_identity_When_checked_Then_reject_unexpected_layers_labels_or_platform(self):
        for key, value in (("Architecture", "arm64"), ("Id", IDS["issuer"]), ("RootFS", {"Layers": ["other"]})):
            with self.assertRaises(ValueError):
                audit.check_config({**image(), key: value}, "api", RECEIPT)
        info = image()
        info["Config"]["Labels"]["org.openidentity.release"] = "c" * 64
        with self.assertRaises(ValueError):
            audit.check_config(info, "api", RECEIPT)

    def test_Given_untrusted_receipt_When_inspecting_Then_never_pass_tags_to_docker(self):
        with patch.object(audit.manifest, "verify"), patch.object(audit, "command") as command:
            for changed in ({"api": "tag"}, {**IDS, "api": "latest"}, {**IDS, "issuer": IDS["api"]}):
                with self.assertRaises(ValueError):
                    audit.verify(Path("."), RECEIPT["revision"], RECEIPT["digest"], {**RECEIPT, "images": changed})
            command.assert_not_called()

    def test_Given_changed_archive_When_reading_Then_reject_drift_without_extraction(self):
        folder = Path(self.enterContext(TemporaryDirectory()))
        (folder / "data").write_bytes(b"abc")
        audit.check_archive(archive(), folder)
        for changed in ({"name": "app/../data"}, {"name": "/app/data"}, {"name": "app/other"},
                        {"mode": 0o666}, {"owner": 1}, {"data": b"xyz"}, {"copies": 0}, {"copies": 2},
                        {"kind": tarfile.SYMTYPE}, {"kind": tarfile.LNKTYPE}, {"kind": tarfile.FIFOTYPE}):
            with self.subTest(change=changed), self.assertRaises(ValueError):
                audit.check_archive(archive(**changed), folder)
        with self.assertRaises(tarfile.TarError):
            audit.check_archive(BytesIO(archive().getvalue()[:1025]), folder)

    def test_Given_failed_copy_When_inspecting_Then_remove_only_created_container(self):
        container = "d" * 64
        for failure in (subprocess.CalledProcessError(1, "docker"), subprocess.TimeoutExpired("docker", 120)):
            steps = [subprocess.CompletedProcess([], 0, b"[{}]"),
                     subprocess.CompletedProcess([], 0, container.encode()), failure, None]
            with patch.object(audit, "check_config"), patch.object(audit, "command", side_effect=steps) as command:
                with self.assertRaises(type(failure)):
                    audit.inspect_role(Path("."), "api", RECEIPT)
                calls = [call.args for call in command.call_args_list]
                self.assertEqual(["image", "create", "cp", "rm"], [c[0] for c in calls])
                self.assertEqual(("rm", "-v", container), calls[-1])
                self.assertIn("--pull=never", calls[1])


if __name__ == "__main__":
    run(5)
