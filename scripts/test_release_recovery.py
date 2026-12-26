"""Bound recovery from the earliest capture through dependency checks and exact revocation evidence."""
from contextlib import contextmanager
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import Mock, patch

from control_runner import run
from product_release import installation, invalidation, recovery, rollover


class RecoveryTests(unittest.TestCase):
    def test_Given_ExactBoundaries_When_Timing_Then_UseInclusiveUnroundedIntervals(self):
        point, duration = 900_000_000_000, 3_600_000_000_000
        result = recovery.evaluate("SqlServer", (0, "start"), (point, "loss"), (point + duration, "end"))
        self.assertIn("point_age_ns=900000000000 recovery_ns=3600000000000", result)
        for age, elapsed in ((point + 1, 1), (1, duration + 1), (0, 1), (1, 0), (-1, 1), (1, -1)):
            with self.assertRaises(ValueError):
                recovery.evaluate("SqlServer", (0, "start"), (age, "loss"), (age + elapsed, "end"))

    def test_Given_SimulatedIncident_When_Recording_Then_IncludeBothBackupsAndAllRecoveryChecks(self):
        events = []

        @contextmanager
        def archives(owner):
            events.append("dump")
            yield lambda: events.append("restore")
            events.append("clean")

        def checkpoint():
            events.append("time")
            return len(events), "utc"

        with patch.object(recovery, "checkpoint", side_effect=checkpoint), patch.object(recovery, "revoked"), \
                patch.object(recovery, "invalidation") as actions, patch.object(recovery, "advance"), \
                patch.object(recovery, "reconcile", side_effect=lambda *_: events.append("reconcile")):
            actions.invalidate.side_effect = lambda *_: events.append("revoke")
            recovery.check(Mock(provider="PostgreSql"), {}, {}, [], archives, lambda: events.append("capture"))
        self.assertEqual(["time", "capture", "dump", "revoke", "time", "restore", "reconcile", "clean", "time"], events)

    def test_Given_IncompleteRecovery_When_Checking_Then_StopWithoutRecoveryEvidence(self):
        for failure in ("stale", "time", "equal", "dependency", "restored", "source"):
            start = Mock()
            with patch.object(recovery, "verify"), patch.object(recovery, "invalidation") as actions, \
                    self.assertRaises(ValueError):
                actions.verify.side_effect = [ValueError] if failure == "stale" else [None, None, ValueError]
                if failure == "restored":
                    actions.verify.side_effect = [None, ValueError]
                actions.invalidate.return_value = {"time": 9, "equal": 10}.get(failure, 11)
                if failure == "dependency":
                    start.side_effect = ValueError
                recovery.reconcile(Mock(), {}, {}, {}, [], Mock(), 10, start)
            self.assertEqual(0 if failure in ("time", "stale", "equal") else 1, start.call_count)
            self.assertEqual(0 if failure == "stale" else 1, actions.invalidate.call_count)
            self.assertEqual({"restored": 2, "source": 3}.get(failure, 1), actions.verify.call_count)

    def test_Given_UnexpectedGrantOrMissingWitness_When_Verifying_Then_RejectEitherStore(self):
        case = invalidation.Scenario("test-user", "A" * 64, 100)
        valid = ["1", "2", "1", case.digest + "|111"]
        owner = Mock()
        for bad in (valid[:-1], [*valid, "extra"], ["1", "2", "0", valid[3]], [*valid[:3], case.digest + "|110"]):
            for results in ([bad], [valid, bad]):
                owner.query.side_effect = results
                with self.assertRaises(ValueError):
                    invalidation.verify(owner, case, 111)

    def test_Given_RecoveredSessions_When_Checking_Then_RequireOriginalExpiryAndCorrelatedAudit(self):
        created = 638_355_968_000_000_000
        case = invalidation.Scenario("subject", "A" * 64, created)
        binding = "subject|synthetic-recovery-source|"
        source = [binding + "1|2|1700000000|1700028800"]
        ticket = [f"{binding}{case.digest}|1|{created}|638356256000000000|638355986000000000|{created + 1}|1"]
        audit = [f"{case.digest}|1|1|{created}|1|1|1", f"{case.digest}|3|1|{created + 1}|1|0|0", "0"]
        owner = Mock()
        owner.query.side_effect = [source, ticket, audit]
        invalidation.verify_sessions(owner, case, created + 1)
        for outcome in ([[source[0].replace("|1|2|", "|0|2|")]], [[source[0][:-1] + "1"]],
                        [source, [ticket[0][:-1] + "0"]], [source, [ticket[0].replace(str(created + 1), "0")]],
                        [source, [ticket[0].replace("638356256", "638356257")]],
                        [source, [ticket[0].replace("638355986", "638355987")]],
                        [source, ticket, [audit[0], "0"]], [source, ticket, [*audit[:2], "1"]],
                        [source, ticket, [audit[0][:-3] + "0|1", *audit[1:]]],
                        [source, ticket, [audit[0][:-1] + "0", *audit[1:]]]):
            owner.query.side_effect = outcome
            with self.assertRaises(ValueError):
                invalidation.verify_sessions(owner, case, created + 1)

    def test_Given_InvalidTimeOrPartialFailure_When_Revoking_Then_NoRetry(self):
        case = invalidation.Scenario("subject", "A" * 64, 100)
        owner = Mock(provider="SqlServer")
        for bad in (100, case.expires):
            with patch.object(invalidation, "ticks", return_value=bad), self.assertRaises(ValueError):
                invalidation.invalidate(owner, case)
        owner.query.assert_not_called()
        with patch.object(invalidation, "ticks", return_value=110), self.assertRaises(RuntimeError):
            owner.query.side_effect = [[], RuntimeError]
            invalidation.invalidate(owner, case)
        self.assertEqual(["platform", "adminsessions"], [command.args[1] for command in owner.query.call_args_list])
        for command in owner.query.call_args_list:
            self.assertIn("BEGIN TRANSACTION", command.args[0])
            self.assertIn("INSERT INTO ReleaseInvalidation", command.args[0])
            self.assertTrue(command.args[0].endswith("COMMIT;"))

    def test_Given_DamagedKeyBackup_When_Starting_Then_NoIssuerLaunch(self):
        with TemporaryDirectory() as directory, patch.object(rollover, "observe") as start:
            backup = Path(directory)
            vault, ring = backup / "vault", backup / "ring"
            for path in (vault, ring):
                path.mkdir()
                (path / "file").write_bytes(b"original")
            snapshot = rollover.snapshot(ring)
            for path in (vault, ring):
                (path / "file").write_bytes(b"damaged")
                with self.assertRaises(ValueError):
                    rollover.restore_dependencies(Mock(), Mock(), backup, {}, snapshot, snapshot)
                (path / "file").write_bytes(b"original")
            start.assert_not_called()

    def test_Given_ChangedPackage_When_Recovering_Then_StopBeforeUsingRecoveredKeys(self):
        def recover(*args):
            args[-1]()()

        owner = Mock(provider="SqlServer")
        with patch.object(rollover, "prepared") as prepared, patch.object(installation, "histories"), \
                patch.object(installation, "bootstrap_state") as state, patch.object(recovery, "check", side_effect=recover), \
                patch.object(installation.manifest, "verify", side_effect=ValueError) as verify, self.assertRaises(ValueError):
            state.fingerprints.return_value = []
            installation.recovery_drill("root", "revision", "digest", owner, Mock(), {}, {}, [])
        verify.assert_called_once_with("root", "revision", "digest")
        prepared.return_value.__enter__.return_value.return_value.assert_not_called()


if __name__ == "__main__":
    run(8)
