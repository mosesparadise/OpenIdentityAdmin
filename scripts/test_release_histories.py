"""Verify that repeat installation cannot be credited for unchanged counts alone."""
from pathlib import Path
import unittest
from unittest.mock import MagicMock, Mock, call, patch

from control_runner import run
from product_release import histories, installation, publish

PLATFORM = ["00000000000001_One|10.0.16", "00000000000002_Two|10.0.16", "00000000000003_Three|10.0.16"]
SESSIONS = ["00000000000004_Sessions|10.0.16"]


class HistoryTests(unittest.TestCase):
    def test_Given_RealRevision_When_ResolvingCatalog_Then_BothStoresAreProviderSpecific(self):
        revision = publish.revision()
        for store, count in (("platform", 42), ("adminsessions", 7)):
            pg = histories.catalog(revision, "PostgreSql", store)
            sql = histories.catalog(revision, "SqlServer", store)
            self.assertEqual(count, len(pg))
            self.assertEqual(count, len(sql))
            self.assertNotEqual(pg, sql)

    def test_Given_OrphanedOrMissingMigration_When_EnumeratingCommit_Then_Reject(self):
        for name in ("", "20260101010101_First.cs", "20260101010101_First.Designer.cs", "other.cs"):
            with patch.object(histories.subprocess, "check_output",
                              return_value="PlatformDbContextModelSnapshot.cs\n" + name) as git, self.assertRaises(ValueError):
                histories.catalog("a" * 40, "PostgreSql", "platform")
            self.assertTrue(git.call_args.args[0][-1].startswith("a" * 40 + ":"))

    def test_Given_HistoryDrift_When_ComparingFullSequence_Then_Reject(self):
        expected = {"platform": PLATFORM, "adminsessions": SESSIONS}
        for changed in (PLATFORM[:1] + PLATFORM[2:], PLATFORM + SESSIONS, PLATFORM[::-1],
                        [PLATFORM[0], PLATFORM[0], PLATFORM[2]], ["other|10.0.16", *PLATFORM[1:]],
                        [PLATFORM[0].replace("10.0.16", "10.0.15"), *PLATFORM[1:]]):
            database = Mock()
            database.query.return_value = changed
            with self.assertRaises(ValueError):
                histories.verify(database, expected)
        database.query.side_effect = [PLATFORM, PLATFORM]
        with self.assertRaises(ValueError):
            histories.verify(database, expected)
        self.assertEqual("adminsessions", database.query.call_args.args[1])

    def test_Given_TableOrDataLoss_When_CheckingContinuity_Then_Reject(self):
        before = {"platform": ("first", ["a"]), "adminsessions": ("second", ["b"])}
        for changes in ([], ["first"], ["second", "second"]):
            database = Mock()
            database.query.side_effect = [["a"], ["first"], ["b"], changes]
            with self.assertRaises(ValueError):
                histories.verify_continuity(database, before)
        database.query.side_effect = [["replacement"]]
        with self.assertRaises(ValueError):
            histories.verify_continuity(database, before)

    def test_Given_RepeatFailure_When_Rehearsing_Then_ReleaseSameEngineWithoutRetry(self):
        engine = MagicMock()
        database = engine.__enter__.return_value
        root = Path("release")
        with patch.object(installation.manifest, "verify"), patch.object(installation, "isolated", return_value=engine), \
                patch.object(installation, "create_empty") as create, patch.object(installation, "check_install"), \
                patch.object(installation, "histories") as evidence, patch.object(
                    installation, "upgrade", side_effect=[None, RuntimeError]) as command, self.assertRaises(RuntimeError):
            installation.rehearse(root, "revision", "digest")
        create.assert_called_once_with(database)
        self.assertEqual([call(root, database)] * 2, command.call_args_list)
        engine.__exit__.assert_called_once()
        evidence.verify.assert_called_once()
        evidence.verify_continuity.assert_not_called()


if __name__ == "__main__":
    run(5)
