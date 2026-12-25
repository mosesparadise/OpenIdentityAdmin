"""Exercise refusal paths around real release installation."""
import os
from pathlib import Path
import subprocess
import unittest
from unittest.mock import Mock, call, patch

from control_runner import run
from product_release import installation, stores


class InstallationTests(unittest.TestCase):
    def test_Given_UnexpectedBindings_When_ResolvingPort_Then_Reject(self):
        valid = {"HostIp": "127.0.0.1", "HostPort": "52631"}
        self.assertEqual(52631, stores.local_port({"5432/tcp": [valid]}, 5432))
        for bad in ({}, {"123/tcp": [valid]}, {"5432/tcp": [valid, valid]},
                    {"5432/tcp": [{**valid, "HostIp": "0.0.0.0"}]},
                    {"5432/tcp": [{**valid, "HostPort": "5432;host=external"}]},
                    {"5432/tcp": [{**valid, "HostPort": "65536"}]}):
            with self.assertRaises(ValueError):
                stores.local_port(bad, 5432)

    def test_Given_MismatchedImage_When_Inspecting_Then_DoNotCreateDatabase(self):
        with patch.object(stores, "docker", return_value='["wrong"]') as tool, self.assertRaises(ValueError):
            with stores.isolated("SqlServer"):
                self.fail("Unexpected database")
        self.assertFalse(any("create" in args.args for args in tool.call_args_list))

    def test_Given_UnavailableEngine_When_ReadinessExpires_Then_RemoveOnlyOwnedResources(self):
        identifier = "a" * 64
        ports = '{"5432/tcp":[{"HostIp":"127.0.0.1","HostPort":"52410"}]}'
        with patch.object(stores, "pinned", return_value="image"), patch.object(
                stores, "docker", side_effect=[identifier, "", ports, ""]) as tool, patch.object(
                stores.time, "monotonic", side_effect=[0, 121]), self.assertRaises(TimeoutError):
            with stores.isolated("PostgreSql"):
                self.fail("Unexpected database")
        self.assertEqual(call("rm", "-fv", identifier), tool.call_args)
        self.assertNotIn(tool.call_args_list[0].kwargs["values"]["POSTGRES_PASSWORD"], str(tool.call_args_list[0].args))

    def test_Given_PrivateSql_When_CommandFails_Then_ErrorAndArgumentsAreSafe(self):
        database = stores.Database("SqlServer", "owned", 12345, "synthetic-local")
        with patch.object(subprocess, "run", return_value=Mock(returncode=1, stderr="private-output")) as tool:
            with self.assertRaisesRegex(RuntimeError, "^Release database command failed$"):
                database.query("private-query")
        self.assertNotIn("synthetic-local", str(tool.call_args.args))
        self.assertNotIn("private-query", str(tool.call_args.args))
        self.assertEqual("synthetic-local", tool.call_args.kwargs["env"]["SQLCMDPASSWORD"])

    def test_Given_ExistingApplicationData_When_Starting_Then_RejectBeforeMigration(self):
        database = Mock()
        database.query.side_effect = [[], ["0"], [], ["1"]]
        with self.assertRaises(ValueError):
            installation.create_empty(database)

    def test_Given_UpgradeFailure_When_Launching_Then_NoRetryOrAmbientSettings(self):
        database = stores.Database("PostgreSql", "owned", 34567, "synthetic-local")
        for failure in (1, 2, subprocess.TimeoutExpired("dotnet", 210)):
            outcome = Mock(returncode=failure) if isinstance(failure, int) else failure
            with patch.dict(os.environ, {"Identity__LocalDemo": "true"}), patch.object(
                    subprocess, "run", side_effect=[outcome]) as tool, self.assertRaises((RuntimeError, subprocess.TimeoutExpired)):
                installation.upgrade(Path("output"), database)
            tool.assert_called_once()
            self.assertNotIn("synthetic-local", str(tool.call_args.args))
            config = tool.call_args.kwargs["env"]
            self.assertEqual("Production", config["DOTNET_ENVIRONMENT"])
            self.assertEqual("upgrade", config["Operation"])
            self.assertEqual("false", config["LocalDevelopment__ProvisionRuntimeRoles"])
            self.assertNotIn("Identity__LocalDemo", config)
            self.assertIn("Database=platform;", config["ConnectionStrings__platform"])
            self.assertIn("Database=adminsessions;", config["ConnectionStrings__adminsessions"])

    def test_Given_IncompleteOrSeededInstallation_When_CommandSucceeded_Then_Reject(self):
        for bad in ([], ["0"], ["1", "2"], ["error"]):
            database = Mock()
            database.query.side_effect = [*([["0"], ["42"]] + [["0"]] * 5), bad]
            with self.assertRaises(ValueError):
                installation.check_install(database)
            self.assertIn('bff."SessionMigrations"', database.query.call_args.args[0])
        for results in ([["1"]], [["0"], ["42"], ["1"]]):
            database.query.side_effect = results
            with self.assertRaises(ValueError):
                installation.check_install(database)

    def test_Given_ChangedPackage_When_Rehearsing_Then_NoDatabaseOrProcessStarts(self):
        with patch.object(installation, "isolated") as engine, patch.object(
                installation.manifest, "verify", side_effect=ValueError), self.assertRaises(ValueError):
            installation.rehearse(Path("changed"), "revision", "digest")
        engine.assert_not_called()


if __name__ == "__main__":
    run(8)
