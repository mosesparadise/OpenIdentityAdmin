"""Reject false positives in the historical release upgrade rehearsal."""
from pathlib import Path
import unittest
from unittest.mock import Mock, call, patch

from control_runner import run
from product_release import histories, predecessor, publish


class UpgradeTests(unittest.TestCase):
    def test_Given_Predecessor_When_ResolvingPath_Then_BothStoresMustAdvance(self):
        for provider in ("PostgreSql", "SqlServer"):
            before = {key: histories.catalog(predecessor.PRIOR, provider, key) for key in ("platform", "adminsessions")}
            after = {key: histories.catalog(publish.revision(), provider, key) for key in before}
            self.assertEqual([40, 6], list(map(len, before.values())))
            predecessor.check_path(before, after)
            for changed in ([], before["platform"], ["changed"] + after["platform"][1:]):
                with self.assertRaises(ValueError):
                    predecessor.check_path(before, {**after, "platform": changed})
            with self.assertRaises(ValueError):
                predecessor.check_path(before, {**after, "adminsessions": before["adminsessions"]})

    def test_Given_Producer_When_Building_Then_OnlyPublishTheHistoricalMigratorInPrivateScratch(self):
        with patch.object(publish, "snapshot") as snapshot, patch.object(publish, "build") as build:
            with predecessor.producer() as path:
                source, revision, inputs = snapshot.call_args.args
                self.assertEqual("dddc8abbbd481b775a443b63cfb799e89c5be328", revision)
                self.assertIn("NuGet.Config", inputs)
                build.assert_called_once_with(source, path, ("migrator",))
                self.assertFalse(source.exists())
                self.assertTrue(path.exists())
            self.assertFalse(path.exists())

    def test_Given_ChangedOrMissingRevocation_When_CheckingUpgrade_Then_Fail(self):
        first = "prior-platform|synthetic-platform|revoked|refresh_token|1"
        second = "prior-adminsessions|synthetic-adminsessions|revoked|refresh_token|1"
        for bad in ([], [first], [second, second], [second.replace("revoked", "valid")],
                    [second.replace("synthetic", "changed")], [second[:-1] + "0"]):
            database = Mock()
            database.query.side_effect = [[first], bad]
            with self.assertRaises(ValueError):
                predecessor.verify_rows(database)

    def test_Given_TableDrift_When_VerifyingInventory_Then_RequireOnlyReviewedAdditions(self):
        before = {"platform": ["platform|users"], "adminsessions": ["bff|sessions"]}
        expected = {"platform": ["platform|users", "platform|ConfigurationIssue", "platform|ConfigurationJob",
                                 "platform|AuditDispatch"], "adminsessions": ["bff|sessions", "bff|AuditDispatch"]}
        predecessor.verify_tables(before, expected)
        for bad in ([], expected["platform"][1:], before["platform"], [*expected["platform"], "another"]):
            with self.assertRaises(ValueError):
                predecessor.verify_tables(before, {**expected, "platform": bad})
        with self.assertRaises(ValueError):
            predecessor.verify_tables(expected, expected)

    def test_Given_InvalidPriorHistory_When_Rehearsing_Then_NoSeedingOrCurrentInstaller(self):
        database = Mock()
        prior = Path("prior")
        with patch.object(predecessor, "histories") as evidence, patch.object(predecessor, "installation") as process, \
                patch.object(predecessor, "seed") as seed, self.assertRaises(ValueError):
            evidence.expected.side_effect = [{"platform": ["one"], "adminsessions": ["a"]},
                                             {"platform": ["one", "two"], "adminsessions": ["a", "b"]}]
            evidence.verify.side_effect = ValueError
            predecessor.exercise(database, prior, Path("release"), "revision")
        self.assertEqual([call(prior, database)], process.upgrade.call_args_list)
        seed.assert_not_called()


if __name__ == "__main__":
    run(5)
