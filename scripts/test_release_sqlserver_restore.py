"""Require native SQL Server backup integrity, file isolation and explicit access denials."""
from unittest.mock import Mock, call, patch
import unittest

from control_runner import run
from product_release import sqlserver_restore as sql


class SqlRestoreTests(unittest.TestCase):
    def setUp(self):
        self.owner = Mock(provider="SqlServer", user="sa")

    def test_Given_MismatchedMetadata_When_BackingUp_Then_Reject(self):
        with patch.object(sql, "verify_files"), patch.object(sql, "execute", return_value="600 mssql"):
            for metadata in ([], ["adminsessions|D|1|1|0"], ["platform|I|1|1|0"], ["platform|D|0|1|0"],
                             ["platform|D|1|0|0"], ["platform|D|1|1|1"], ["platform|D|1|1|0"] * 2):
                self.owner.query.side_effect = [[], metadata]
                with self.assertRaises(ValueError):
                    sql.backup(self.owner, "platform", "archive")
            self.assertIn("WITH COPY_ONLY, CHECKSUM, STOP_ON_ERROR", self.owner.query.call_args_list[-2].args[0])

    def test_Given_ExistingTargetOrPath_When_Preflighting_Then_RejectBeforeRestore(self):
        self.owner.query.return_value = ["1"]
        for name in ("platform", "other", "restore_platform"):
            with self.assertRaises(ValueError):
                sql.preflight(self.owner, name)
        self.owner.query.assert_called_once()
        self.owner.query.return_value = ["0"]
        with patch.object(sql, "execute", side_effect=[None, None, RuntimeError]) as files, self.assertRaises(RuntimeError):
            sql.preflight(self.owner, "restore_platform")
        self.assertTrue(files.call_args.args[-1].endswith("/restore_platform_log.ldf"))

    def test_Given_TruncatedSecondArchive_When_Verifying_Then_NoRestoreStarts(self):
        self.owner.query.side_effect = [[], RuntimeError]
        with patch.object(sql, "preflight"), self.assertRaises(RuntimeError):
            sql.restore_pair(self.owner, "directory")
        self.assertEqual(2, self.owner.query.call_count)
        for command in self.owner.query.call_args_list:
            self.assertIn("RESTORE VERIFYONLY", command.args[0])
            self.assertIn("WITH CHECKSUM, STOP_ON_ERROR", command.args[0])

    def test_Given_ValidArchives_When_Restoring_Then_BothFilesMoveAndCheckEachDatabase(self):
        self.owner.query.return_value = []
        with patch.object(sql, "preflight"), patch.object(sql, "verify_files"), patch.object(sql, "verify_isolation") as check:
            sql.restore_pair(self.owner, "directory")
        self.assertEqual(2, check.call_count)
        for index, store in enumerate(("platform", "adminsessions")):
            restore, integrity = self.owner.query.call_args_list[2 + index * 2:4 + index * 2]
            statement = restore.args[0]
            self.assertNotIn("REPLACE", statement)
            for part in (f"RESTORE DATABASE [restore_{store}]", f"directory/{store}.bak", "CHECKSUM", "RESTRICTED_USER",
                         f"restore_{store}.mdf", f"restore_{store}_log.ldf"):
                self.assertIn(part, statement)
            self.assertIn(f"DBCC CHECKDB (N'restore_{store}')", integrity.args[0])

    def test_Given_WrongPathsOrUnexpectedFiles_When_Verifying_Then_Reject(self):
        files = ["platform|ROWS|/var/opt/mssql/data/restore_platform.mdf",
                 "platform_log|LOG|/var/opt/mssql/data/restore_platform_log.ldf"]
        for bad in (files[:1], [*files, "extra"], [files[0], files[1].replace("restore_", "")]):
            self.owner.query.return_value = bad
            with self.assertRaises(ValueError):
                sql.verify_files(self.owner, "platform", "restore_platform")

    def test_Given_MissingOrUnrelatedDenial_When_CheckingAccess_Then_Reject(self):
        state = ["restore_platform|ONLINE|RESTRICTED_USER", "0"]
        rows = []
        for role in ("issuer", "api", "worker", "bff", "bootstrap", "registration"):
            source = "adminsessions" if role == "bff" else "platform"
            rows.extend([f"release_{role}|{source}|0|0|0", "916" if role == "bff" else "923"])
        self.owner.query.side_effect = [state, rows]
        sql.verify_isolation(self.owner, "restore_platform")
        for bad in (rows[:-2], [*rows[:-1], "other"], [*rows[:-1], "916"], [*rows[:7], "923", *rows[8:]], [rows[0][:-1] + "1", *rows[1:]]):
            self.owner.query.side_effect = [state, bad]
            with self.assertRaises(ValueError):
                sql.verify_isolation(self.owner, "restore_platform")
        for wrong in ([state[0], "1"], ["restore_platform|ONLINE|MULTI_USER", "0"]):
            self.owner.query.side_effect = [wrong]
            with self.assertRaises(ValueError):
                sql.verify_isolation(self.owner, "restore_platform")

    def test_Given_FailedSecondBackup_When_Exiting_Then_RemovePrivateFiles(self):
        directory = "/tmp/release-0123456789"
        with patch.object(sql, "execute", side_effect=[directory, "700 mssql", "", ""]) as execute, \
                patch.object(sql, "backup", side_effect=[None, RuntimeError]), self.assertRaises(RuntimeError):
            with sql.archives(self.owner):
                self.fail()
        self.assertEqual(call(self.owner, "rm", "-f", directory + "/platform.bak", directory + "/adminsessions.bak"),
                         execute.call_args_list[-2])
        self.assertEqual(call(self.owner, "rmdir", directory), execute.call_args)


if __name__ == "__main__":
    run(7)
