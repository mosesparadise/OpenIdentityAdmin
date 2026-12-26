"""Avoid false restore evidence and protect both original databases."""
from contextlib import contextmanager
from unittest.mock import Mock, call, patch
import unittest

from control_runner import run
from product_release import postgres_restore as pg, recovery, stores

DIRECTORY = "/tmp/release-0123456789"


class PostgresRestoreTests(unittest.TestCase):
    def setUp(self):
        self.owner = stores.Database("PostgreSql", "owned", 55001, "disposable")

    def test_Given_PrivateArchive_When_InvokingNativeTools_Then_NoPasswordInArgumentsOrFileOperations(self):
        with patch.object(pg, "docker") as docker:
            pg.execute(self.owner, "pg_dump", "-Fc")
            self.assertEqual({"PGPASSWORD": "disposable"}, docker.call_args.kwargs["values"])
            self.assertNotIn("disposable", str(docker.call_args.args))
            pg.execute(self.owner, "stat", DIRECTORY)
            self.assertIsNone(docker.call_args.kwargs["values"])

    def test_Given_InvalidDirectoryOrMode_When_BackingUp_Then_RefuseBeforeRestore(self):
        for results, count in ((["/tmp"], 1), ([DIRECTORY, "755", "", ""], 4),
                               ([DIRECTORY, "700", "", "644", "", ""], 6)):
            with patch.object(pg, "execute", side_effect=results) as command, self.assertRaises(ValueError):
                with pg.archives(self.owner):
                    self.fail()
            self.assertEqual(count, command.call_count)

    def test_Given_SecondDumpFailure_When_Exiting_Then_RemoveOnlyOwnedArchives(self):
        outcomes = [DIRECTORY, "700", "", "600", "", RuntimeError(), "", ""]
        with patch.object(pg, "execute", side_effect=outcomes) as command, self.assertRaises(RuntimeError):
            with pg.archives(self.owner):
                self.fail()
        self.assertEqual(call(self.owner, "rm", "-f", DIRECTORY + "/platform.dump", DIRECTORY + "/adminsessions.dump"),
                         command.call_args_list[-2])
        self.assertEqual(call(self.owner, "rmdir", DIRECTORY), command.call_args)

    def test_Given_TruncatedArchive_When_Restoring_Then_StopAfterFirstFailureWithoutOverwrite(self):
        with patch.object(pg, "isolate"), patch.object(pg, "execute", side_effect=RuntimeError) as command, \
                self.assertRaises(RuntimeError):
            pg.restore_pair(self.owner, DIRECTORY)
        command.assert_called_once()
        args = command.call_args.args
        self.assertEqual(("restore_platform", DIRECTORY + "/platform.dump"), args[-2:])
        for option in ("--no-owner", "--no-acl", "--single-transaction", "--exit-on-error"):
            self.assertIn(option, args)
        for option in ("--clean", "--create"):
            self.assertNotIn(option, args)

    def test_Given_SourceOrConnectRights_When_Isolating_Then_Reject(self):
        owner = Mock()
        for name in ("platform", "adminsessions", "other"):
            with self.assertRaises(ValueError):
                pg.isolate(owner, name)
        owner.query.assert_not_called()
        denied = sorted(role + "|0" for role in pg.ROLES)
        for identity, grants in (("platform", denied), ("restore_platform", denied[:-1]),
                                 ("restore_platform", [*denied[:-1], "release_worker|1"])):
            owner.query.side_effect = [[identity + "|postgres"], grants]
            with self.assertRaises(ValueError):
                pg.verify_isolation(owner, "restore_platform")

    def test_Given_RestoredStore_When_Observing_Then_RouteOnlyToDistinctTargets(self):
        owner = Mock()
        target = recovery.Restored(owner)
        target.query("a", "platform")
        target.query("b", "adminsessions")
        with self.assertRaises(ValueError):
            target.query("c", "postgres")
        self.assertEqual([call("a", "restore_platform"), call("b", "restore_adminsessions")], owner.query.call_args_list)
        self.assertFalse(hasattr(target, "connection"))

    def test_Given_OlderBackup_When_Recovering_Then_CompareOldAndNewEvidenceSeparately(self):
        events = []

        @contextmanager
        def archives(owner):
            events.append("backup")
            yield lambda: events.append("restore")
            events.append("dispose")

        def verify(database, expected, marker, initialized):
            events.append((isinstance(database, recovery.Restored), marker))

        with patch.object(recovery, "revoked"), patch.object(recovery, "invalidation") as invalidation, \
                patch.object(recovery, "advance", side_effect=lambda *_: events.append("advance") or "new"), \
                patch.object(recovery, "verify", side_effect=verify):
            invalidation.invalidate.side_effect = [10, 20]
            recovery.check(self.owner, {}, "old", [], archives, lambda: lambda: events.append("cold start"))
        self.assertEqual(["backup", "advance", "restore", (True, "old"), "cold start", (True, "old"),
                          (False, "new"), "dispose"], events)
        self.assertEqual([None, 20, 10], [check.args[2] for check in invalidation.verify.call_args_list])


if __name__ == "__main__":
    run(7)
