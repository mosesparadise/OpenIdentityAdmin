"""Negative controls for the package's runtime authorization checks."""
import subprocess
import unittest
from unittest.mock import Mock, patch

from control_runner import run
from product_release import privileges, stores


class PrivilegeTests(unittest.TestCase):
    def test_Given_PrivilegedOrMissingLogin_When_Binding_Then_RejectWithoutFallback(self):
        owner = stores.Database("SqlServer", "isolated", 5432, "synthetic-owner")
        for name, password in (("sa", "other"), ("release_bff", ""), ("release_worker", "synthetic-owner")):
            with self.assertRaises(ValueError):
                owner.login(name, password)

    def test_Given_Runtime_When_Reading_Then_UseOnlyOwnCredentials(self):
        for provider, key in (("SqlServer", "SQLCMDPASSWORD"), ("PostgreSql", "PGPASSWORD")):
            owner = stores.Database(provider, "isolated", 56443, "synthetic-owner")
            login = owner.login("release_bff", "synthetic-runtime")
            with patch.object(subprocess, "run", return_value=Mock(returncode=0, stdout="1")) as command:
                self.assertEqual(["1"], login.query("SELECT 1;", "adminsessions"))
            self.assertIn("release_bff", command.call_args.args[0])
            self.assertEqual("synthetic-runtime", command.call_args.kwargs["env"][key])
            self.assertNotIn("synthetic-runtime", str(command.call_args.args))
            self.assertNotIn("synthetic-owner", str(command.call_args))
            self.assertIn("release_bff", login.connection("adminsessions"))
            self.assertNotIn("synthetic-owner", login.connection("adminsessions"))

    def test_Given_IncorrectPrincipalStoreOrHistory_When_Verifying_Then_Fail(self):
        valid = "release_api|release_api|platform"
        for responses in ([["sa|dbo|platform"]], [[valid + "wrong"]], [[valid], ["other"]]):
            login = Mock(provider="SqlServer")
            login.query.side_effect = responses
            with self.assertRaises(ValueError):
                privileges.identify(login, "api", {"platform": ["expected"]})

    def test_Given_TransportOrCommandFailure_When_CheckingDenial_Then_Propagate(self):
        for error in (RuntimeError(), TimeoutError()):
            login = Mock(provider="SqlServer")
            login.query.side_effect = error
            with self.assertRaises(type(error)):
                privileges.denied(login, "platform", "bad statement", "229")
            login.query.assert_called_once()

    def test_Given_AmbiguousDenial_When_Probing_Then_RequireSpecificPermissionErrorAndResult(self):
        for provider in ("PostgreSql", "SqlServer"):
            for output in ([], ["1"], ["denied", "denied"]):
                login = Mock(provider=provider)
                login.query.return_value = output
                with self.assertRaises(ValueError):
                    privileges.denied(login, "platform", "test", "229")
                sql = login.query.call_args.args[0]
                if provider == "PostgreSql":
                    self.assertIn("EXCEPTION WHEN insufficient_privilege", sql)
                    self.assertIn("RAISE EXCEPTION", sql)
                else:
                    self.assertIn("ERROR_NUMBER() NOT IN (229) THROW", sql)
                    self.assertIn("THROW 51000", sql)

    def test_Given_IncompleteWrite_When_Probing_Then_FailAndRequireTransactionRollback(self):
        for role in ("issuer", "api", "worker", "bff"):
            login = Mock()
            login.query.return_value = ["0", "0"]
            with self.assertRaises(ValueError):
                privileges.exercise_write(login, role)
            sql, store = login.query.call_args.args
            self.assertEqual("adminsessions" if role == "bff" else "platform", store)
            self.assertTrue(sql.startswith("BEGIN TRANSACTION;"))
            self.assertTrue(sql.endswith("ROLLBACK;"))


if __name__ == "__main__":
    run(6)
