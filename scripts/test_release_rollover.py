"""Reject stale observations, key drift and false recovery evidence."""
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import Mock, patch

from control_runner import run
from product_release import replacement, rollover


def generation(prefix):
    return {purpose: rollover.Credential(Path(prefix + purpose), "disposable", prefix + purpose, purpose + prefix)
            for purpose in ("Signing", "Encryption", "Wrapping")}


def report(keys):
    return {"version": 1, "issuer": "https://issuer.release.invalid/", "capturedAt": 20,
            "items": [{"purpose": p, "role": r, "certificateSha256": c.certificate, "keySha256": c.key,
                       "notBefore": 10, "notAfter": 21} for (p, r), c in keys.items()]}


class RolloverTests(unittest.TestCase):
    def setUp(self):
        self.old, self.new = generation("old"), generation("new")
        self.initial, self.staged, self.active, self.retired = rollover.slots(self.old, self.new)

    def test_Given_TwoGenerations_When_Rotating_Then_SwitchOnlyAfterStagingAndKeepOldWrapper(self):
        self.assertEqual([3, 5, 6, 4], list(map(len, (self.initial, self.staged, self.active, self.retired))))
        for purpose in self.old:
            self.assertEqual(self.old[purpose], self.initial[purpose, "Active"])
            self.assertEqual(self.old[purpose], self.staged[purpose, "Active"])
            self.assertEqual(self.old[purpose], self.active[purpose, "Retiring"])
            self.assertEqual(self.new[purpose], self.active[purpose, "Active"])
            self.assertEqual(self.new[purpose], self.retired[purpose, "Active"])
        for purpose in ("Signing", "Encryption"):
            self.assertEqual(self.new[purpose], self.staged[purpose, "Staged"])
        self.assertEqual(self.old["Wrapping"], self.retired["Wrapping", "Retiring"])

    def test_Given_StaleOrMisboundReport_When_Checking_Then_Deny(self):
        current = report(self.staged)
        rollover.verify(current, self.staged, 20, 20)
        for drift in (dict(issuer="other"), dict(version=True), dict(capturedAt=19), dict(capturedAt=21),
                      dict(private="unexpected"), dict(items=current["items"][1:]), dict(items=current["items"] * 2)):
            with self.assertRaises(ValueError):
                rollover.verify({**current, **drift}, self.staged, 20, 20)

    def test_Given_CertificateOrPurposeDrift_When_Checking_Then_Deny(self):
        for drift in (dict(role="Staged"), dict(purpose="Encryption"), dict(keySha256="changed"),
                      dict(certificateSha256="changed"), dict(notAfter=20), dict(notBefore=21), dict(extra="value")):
            current = report(self.active)
            current["items"][0].update(drift)
            with self.assertRaises(ValueError):
                rollover.verify(current, self.active, 20, 20)

    def test_Given_MissingWrapper_When_Starting_Then_OnlyExactProtectedFailureCounts(self):
        with patch.object(replacement, "settings", return_value={}), patch.object(subprocess, "run") as tool:
            for code, error, output in ((0, rollover.DENIAL, b""), (2, b"database", b""), (2, rollover.DENIAL, b"extra")):
                tool.return_value = Mock(returncode=code, stderr=error, stdout=output)
                with self.assertRaises(ValueError):
                    rollover.reject_missing(Path("root"), Mock(), Path("ring"), self.retired)
            tool.return_value = Mock(returncode=2, stderr=rollover.DENIAL, stdout=b"")
            rollover.reject_missing(Path("root"), Mock(), Path("ring"), self.retired)
            config = tool.call_args.kwargs["env"]
            self.assertNotIn("Identity__Protection__DataProtection__Previous__0__Path", config)
            self.assertEqual("newWrapping", config["Identity__Protection__DataProtection__Current__Path"])
            self.assertNotIn("disposable", str(tool.call_args.args))

    def test_Given_EmptyOrReplacedRing_When_Comparing_Then_Reject(self):
        with TemporaryDirectory() as temporary:
            directory = Path(temporary)
            with self.assertRaises(ValueError):
                rollover.snapshot(directory)
            key = directory / "key-1.xml"
            key.write_bytes(b"one")
            original = rollover.snapshot(directory)
            key.write_bytes(b"two")
            self.assertNotEqual(original, rollover.snapshot(directory))
            (directory / "link").symlink_to(key)
            with self.assertRaises(ValueError):
                rollover.snapshot(directory)

    def test_Given_ExtraActivationOrWrongRole_When_Launching_Then_NoProcess(self):
        for role, name in (("issuer", "Pilot__Enabled"), ("api", "Identity__Issuer")):
            with patch.object(replacement, "settings", return_value={}), patch.object(subprocess, "Popen") as launch, \
                    self.assertRaises(ValueError):
                with replacement.running(Path("root"), role, Mock(), protection={name: "true"}):
                    pass
            launch.assert_not_called()


if __name__ == "__main__":
    run(6)
