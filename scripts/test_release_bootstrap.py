"""Demand exact private command outcomes and durable bootstrap evidence."""
import os
from pathlib import Path
import subprocess
import unittest
from unittest.mock import Mock, patch

from control_runner import run
from product_release import bootstrap, bootstrap_state, stores


class BootstrapTests(unittest.TestCase):
    def setUp(self):
        self.root = Path("release")
        self.login = stores.Database("SqlServer", "owned", 45211, "disposable", user="release_bootstrap")

    def test_Given_Pipe_When_Invoking_Then_RejectInheritedCredentialsAndKeepInputPrivate(self):
        with patch.dict(os.environ, {"ConnectionStrings__adminsessions": "unwanted"}), patch.object(
                subprocess, "run", return_value=Mock(returncode=0, stdout=b"success\n", stderr=b"")) as command:
            bootstrap.invoke(self.root, self.login, bootstrap.ACCOUNT, {"password": "private-sentinel"}, (0, "success"))
        options = command.call_args.kwargs
        self.assertIn(b"private-sentinel", options["input"])
        self.assertNotIn("private-sentinel", str(options["env"]))
        self.assertNotIn("private-sentinel", str(command.call_args.args))
        self.assertNotIn("ConnectionStrings__adminsessions", options["env"])
        self.assertIn("release_bootstrap", options["env"]["ConnectionStrings__platform"])
        self.assertEqual("false", options["env"]["LocalDevelopment__ProvisionRuntimeRoles"])

    def test_Given_UnexpectedOutput_When_CheckingOutcome_Then_NoSecretOrFalseSuccess(self):
        for status, out, error in ((0, b"success\nextra", b""), (0, b"success\n", b"sentinel"), (1, b"success\n", b"")):
            with patch.object(subprocess, "run", return_value=Mock(returncode=status, stdout=out, stderr=error)), \
                    self.assertRaisesRegex(RuntimeError, "^Unexpected bootstrap (command output|exit code 1, expected 0)$"):
                bootstrap.invoke(self.root, self.login, bootstrap.ACCOUNT, {}, (0, "success"))

    def test_Given_Terminal_When_TimedOut_Then_CloseWithoutSendingInput(self):
        def blocked(command, **options):
            self.assertTrue(os.isatty(options["stdin"]))
            self.assertNotIn("input", options)
            raise subprocess.TimeoutExpired(command, 1)
        with patch.object(subprocess, "run", side_effect=blocked) as command, self.assertRaises(subprocess.TimeoutExpired):
            bootstrap.invoke(self.root, self.login, bootstrap.PROTOCOL, None, bootstrap.INVALID_PROTOCOL)
        with self.assertRaises(OSError):
            os.fstat(command.call_args.kwargs["stdin"])

    def test_Given_CommandReplay_When_AnyEvidenceChanges_Then_Fail(self):
        with patch.object(bootstrap, "invoke") as command, patch.object(bootstrap, "state") as evidence, \
                self.assertRaises(ValueError):
            evidence.fingerprints.side_effect = [["before"]] * 3 + [["after"], ["changed"]]
            bootstrap.administrator(self.root, Mock(), self.login)
        self.assertEqual(4, command.call_count)
        self.assertEqual((0, "Administrator bootstrap already initialized."), command.call_args.args[-1])

    def test_Given_ClientRegistration_When_AccountChanges_Then_Reject(self):
        with patch.object(bootstrap, "administrator"), patch.object(bootstrap, "registration"), \
                patch.object(bootstrap, "operator"), patch.object(bootstrap, "state") as evidence, self.assertRaises(ValueError):
            evidence.fingerprints.side_effect = [["original"], ["changed"]]
            bootstrap.check(self.root, Mock())
        self.assertEqual(2, evidence.fingerprints.call_count)

    def test_Given_ExtraObservation_When_CreatingLogins_Then_DoNotExpandGrants(self):
        with patch.object(bootstrap.state, "OBSERVED", ("unrelated",)), \
                patch.object(bootstrap.privileges, "restricted") as create, \
                patch.object(bootstrap.privileges, "store_boundaries"), patch.object(bootstrap.privileges, "denied"):
            bootstrap.operator(Mock(), bootstrap.ACCOUNT)
            bootstrap.operator(Mock(), bootstrap.PROTOCOL)
        account, protocol = create.call_args_list
        self.assertNotEqual(account.args[1], protocol.args[1])
        self.assertNotIn("OpenIddictApplications", str(account.args[3]))
        self.assertNotIn("AspNetUsers", str(protocol.args[3]))
        self.assertNotIn("unrelated", str(create.call_args_list))

    def test_Given_MissingOrUnboundedDigest_When_CheckingEvidence_Then_Fail(self):
        owner = Mock(provider="PostgreSql")
        for output in ([], [""], ["x" * 64], ["a" * 65]):
            owner.query.return_value = output
            with self.assertRaises(ValueError):
                bootstrap_state.fingerprints(owner)

    def test_Given_UnexpectedAuthority_When_CheckingInertState_Then_Fail(self):
        owner = Mock()
        for output in ([["1"]], [["0"] * 6, ["1"]]):
            owner.query.side_effect = output
            with self.assertRaises(ValueError):
                bootstrap_state.inert(owner)


if __name__ == "__main__":
    run(8)
