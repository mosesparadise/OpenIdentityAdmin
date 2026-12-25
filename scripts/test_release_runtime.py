"""Seed restrictions and execution failures independently of the actual Docker rehearsal."""
import json
import subprocess
import unittest
from unittest.mock import patch

from control_runner import run
from product_release import runtime

IMAGE = "sha256:" + "1" * 64
CONTAINER = "2" * 64
SAMPLE = {"images": {"issuer": IMAGE}}


def configuration():
    return {
        "Config": {"User": "1654:1654"},
        "Image": IMAGE,
        "HostConfig": {
            "Privileged": False, "ReadonlyRootfs": True, "IpcMode": "none", "NetworkMode": "none",
            "PidsLimit": 256, "LogConfig": {"Type": "none"}, "CapDrop": ["ALL"],
            "SecurityOpt": ["no-new-privileges=true"],
            "Tmpfs": {"/tmp": "rw,noexec,nosuid,nodev,size=64m,mode=0700,uid=1654,gid=1654"},
            "Ulimits": [{"Name": "core", "Soft": 0, "Hard": 0}],
        },
    }


def reply(output):
    return subprocess.CompletedProcess([], 0, output)


class RuntimeTests(unittest.TestCase):
    """Container creation alone never counts as a successful isolation check."""

    def test_Given_unsafe_defaults_When_reviewing_Then_each_missing_restriction_blocks_start(self):
        runtime.check_policy(configuration(), IMAGE)
        for key, value in (("ReadonlyRootfs", False), ("Privileged", True), ("NetworkMode", "bridge"),
                           ("PidsLimit", -1), ("IpcMode", "host"), ("PidMode", "host"), ("UTSMode", "host"),
                           ("Tmpfs", {"/tmp": "exec"}), ("CapDrop", []), ("CapAdd", ["ALL"]), ("SecurityOpt", []),
                           ("Binds", ["/tmp"]), ("VolumesFrom", ["other"]), ("Mounts", [{}]), ("PortBindings", {"80": []}),
                           ("LogConfig", {"Type": "json-file"}), ("Ulimits", [])):
            info = configuration()
            info["HostConfig"][key] = value
            with self.subTest(field=key), self.assertRaises(ValueError):
                runtime.check_policy(info, IMAGE)

    def test_Given_wrong_user_When_created_Then_cleanup_without_starting(self):
        info = configuration()
        info["Config"]["User"] = "root"
        with patch.object(runtime, "command", side_effect=[reply(CONTAINER.encode()), reply(json.dumps([info])), None]) as command:
            with self.assertRaises(ValueError):
                runtime.rehearse(SAMPLE)
            self.assertEqual(["create", "container", "rm"], [call.args[0] for call in command.call_args_list])

    def test_Given_clean_container_When_started_twice_Then_check_both_exits_and_cleanup(self):
        steps = [reply(CONTAINER.encode()), reply(json.dumps([configuration()])), None, reply(b"0"), None, reply(b"0"), None]
        with patch.object(runtime, "command", side_effect=steps) as command:
            runtime.rehearse(SAMPLE)
            self.assertEqual(["create", "container", "start", "wait", "start", "wait", "rm"],
                             [call.args[0] for call in command.call_args_list])
            self.assertIn("--pull=never", command.call_args_list[0].args)
            self.assertEqual(("rm", "-fv", CONTAINER), command.call_args.args)

    def test_Given_unsuccessful_wait_When_rehearsing_Then_fail_and_force_cleanup(self):
        for outcome in (reply(b"1"), reply(b""), subprocess.TimeoutExpired("docker", 1)):
            steps = [reply(CONTAINER.encode()), reply(json.dumps([configuration()])), None, outcome, None]
            with patch.object(runtime, "command", side_effect=steps) as command:
                with self.assertRaises((ValueError, subprocess.TimeoutExpired)):
                    runtime.rehearse(SAMPLE)
                self.assertEqual(("rm", "-fv", CONTAINER), command.call_args.args)

    def test_Given_mutable_image_When_creating_Then_no_command_is_sent(self):
        with patch.object(runtime, "command") as command, self.assertRaises(ValueError):
            runtime.rehearse({"images": {"api": "latest"}})
        command.assert_not_called()


if __name__ == "__main__":
    run(5)
