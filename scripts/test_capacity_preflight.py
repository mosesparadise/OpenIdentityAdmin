"""Capacity bounds must never confer benchmark approval."""
import json
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
import unittest

from capacity import preflight
from control_runner import run


class PreflightTests(unittest.TestCase):
    def test_Given_ReviewedPolicy_When_Empty_Then_SeparateCeilingsStillRequireMeasurement(self):
        result = preflight.evaluate(0, 0, 0)
        self.assertEqual("measurement-required", result["status"])
        self.assertEqual(600, result["uncredited_per_minute_per_issuer"])
        self.assertEqual(1_800, result["protected_per_minute_per_issuer"])
        self.assertEqual(3_600, result["protected_per_minute"])
        self.assertEqual(111_600, result["in_window_upper_bound"])
        self.assertEqual(90_000, result["in_window_success_upper_bound"])
        self.assertEqual(110_000, result["retained_headroom"])
        self.assertEqual(15_000, result["warmup_machine_reservation"])
        self.assertEqual(6_000, result["warmup_read_offers"])
        self.assertEqual(95_000, result["measurement_headroom"])
        self.assertEqual(35_965, result["read_successes_required"])
        self.assertEqual(89_911, result["exchange_successes_required"])

    def test_Given_WarmStore_When_Modeling_Then_CountAllOccupiedSlotsOnceAcrossBothNodes(self):
        for total, machine, grants, available in (
                (10_000, 0, 0, 110_000), (20_000, 0, 2_000, 110_000), (20_001, 0, 0, 0),
                (129_999, 109_999, 0, 1), (110_000, 110_000, 0, 0), (110_001, 110_001, 0, 0),
                (20_089, 20_089, 0, 89_911), (20_090, 20_090, 0, 89_910),
                (20_001, 1, 0, 109_999), (0, 0, 2_001, 0)):
            with self.subTest(total=total, machine=machine, grants=grants):
                result = preflight.evaluate(total, grants, machine)
                self.assertEqual(total - machine, result["other_managed_tokens"])
                self.assertEqual(available, result["retained_headroom"])
                usable = max(0, available - 15_000)
                self.assertEqual(usable, result["measurement_headroom"])
                self.assertEqual("blocked" if usable < 89_911 else "measurement-required", result["status"])
                self.assertEqual(min(90_000, usable), result["in_window_success_upper_bound"])

    def test_Given_WarmupAndExistingMachineRows_When_Budgeting_Then_ReserveAllWarmupWritesOnce(self):
        for seconds, windows in ((1, 32), (60, 32), (61, 33), (299, 36), (300, 36)):
            for over in (0, 1):
                with self.subTest(seconds=seconds, over=over):
                    stored = 20_089 - 50 * seconds + over
                    result = preflight.evaluate(stored + 10_000, 0, stored, warmup_seconds=seconds)
                    self.assertEqual(windows, result["run_window_limit_per_issuer"])
                    self.assertEqual(89_911 - over, result["measurement_headroom"])
                    self.assertEqual("blocked" if over else "measurement-required", result["status"])

    def test_Given_CompetingMachines_When_Reserving_Then_CountSharedStorageAndSeparateAdmission(self):
        result = preflight.evaluate(10_000, 0, 0, competing_attempts=(120, 40), competing_machines=[80, 60])
        self.assertEqual(5_040, result["competing_machine_reservation"])
        self.assertEqual(89_960, result["in_window_success_upper_bound"])
        self.assertEqual([1_600, 1_700], [peer["exchange_permits_left"] for peer in result["issuers"]])
        self.assertEqual([480, 560], [peer["uncredited_slots_left"] for peer in result["issuers"]])
        self.assertEqual("measurement-required", result["status"])
        self.assertEqual("blocked", preflight.evaluate(0, 0, 0, competing_machines=(80, 62))["status"])

    def test_Given_CommittedLosses_When_Reserving_Then_ChargeOneAttemptAndOneRowPerLostExchange(self):
        result = preflight.evaluate(15_089, 0, 5_089, competing_attempts=(1, 0), committed_attempts=(1, 0))
        self.assertEqual(89_875, result["measurement_headroom"])
        self.assertEqual("blocked", result["status"])
        self.assertEqual(1_799, result["issuers"][0]["exchange_permits_left"])
        self.assertEqual(599, result["issuers"][0]["uncredited_slots_left"])
        result = preflight.evaluate(0, 0, 0, competing_attempts=(90, 75), committed_attempts=(75, 75))
        self.assertEqual(89_600, result["measurement_headroom"])
        self.assertEqual("blocked", result["status"])
        with self.assertRaises(ValueError):
            preflight.evaluate(0, 0, 0, competing_attempts=(3, 0), committed_attempts=(0, 1))

    def test_Given_CommandLineBudget_When_Invoked_Then_ReportEachPeerAndPreserveExitCodes(self):
        command = [sys.executable, str(Path(preflight.__file__)), "--managed-tokens", "10000", "--machine-tokens", "0",
                   "--managed-authorizations", "0", "--competing-attempts", "120", "40", "--competing-machines", "80", "60"]
        for extras, status in (([], 0), (["--committed-attempts", "1", "1"], 1),
                               (["--warmup-seconds", "0"], 2), (["--competing-machines", "1"], 2)):
            with self.subTest(extras=extras):
                run = subprocess.run([*command, *extras], capture_output=True, timeout=10, check=False)
                self.assertEqual(status, run.returncode)
                if status == 2:
                    self.assertFalse(run.stdout)
                else:
                    report = json.loads(run.stdout)
                    self.assertEqual(89_960 if status == 0 else 89_888, report["measurement_headroom"])
                    self.assertEqual([120, 40], [peer["competing_attempts"] for peer in report["issuers"]])

    def test_Given_OneSaturatedPeer_When_Alternating_Then_SpareCapacityCannotCoverItsOffers(self):
        for traffic in ((600, 0), (0, 601), (0, 1_800)):
            result = preflight.evaluate(0, 0, 0, competing_attempts=traffic)
            self.assertEqual(45_000, result["in_window_success_upper_bound"])
            self.assertEqual("blocked", result["status"])
        crowded = preflight.evaluate(0, 0, 0, competing_attempts=(400, 0))
        self.assertEqual(88_400, crowded["in_window_success_upper_bound"])

    def test_Given_IncompleteOrInvalidBudgets_When_Evaluating_Then_RejectWithoutGuessing(self):
        for seconds in (0, 301, True, 1.5, None):
            with self.assertRaises(ValueError):
                preflight.evaluate(0, 0, 0, warmup_seconds=seconds)
        for traffic in (None, 1, (1,), (1, 2, 3), (True, 0), (0, -1), (0, 1.0), "00"):
            with self.assertRaises(ValueError):
                preflight.evaluate(0, 0, 0, competing_attempts=traffic)
            with self.assertRaises(ValueError):
                preflight.evaluate(0, 0, 0, competing_machines=traffic)
            with self.assertRaises(ValueError):
                preflight.evaluate(0, 0, 0, committed_attempts=traffic)

    def test_Given_ExactErrorBoundary_When_Counting_Then_RequireStrictInequality(self):
        for offers, successes in ((1, 1), (999, 999), (1000, 1000), (1001, 1000), (2000, 1999)):
            self.assertEqual(successes, preflight.minimum_successes(offers))

    def test_Given_InvalidCounts_When_Evaluating_Then_RejectWithoutGuessing(self):
        for value in (-1, None, True, "0", 0.5):
            with self.assertRaises(ValueError):
                preflight.evaluate(value, 0, 0)
            with self.assertRaises(ValueError):
                preflight.evaluate(0, value, 0)
            with self.assertRaises(ValueError):
                preflight.evaluate(1, 0, value)
            with self.assertRaises(ValueError):
                preflight.minimum_successes(value)
        with self.assertRaises(ValueError):
            preflight.evaluate(9, 0, 10)
        with self.assertRaises(ValueError):
            preflight.minimum_successes(0)

    def test_Given_ChangedWiringOrBudget_When_Evaluating_Then_RequireNewReview(self):
        with TemporaryDirectory() as directory:
            root = Path(directory)
            with self.assertRaises(FileNotFoundError):
                preflight.evaluate(0, 0, 0, root=root)
            sources = preflight.reviewed_sources(preflight.ROOT)
            for path, body in sources.items():
                (root / path).parent.mkdir(parents=True, exist_ok=True)
                (root / path).write_text(body)
            for path, body in sources.items():
                (root / path).write_text(body + "\n")
                with self.assertRaises(ValueError):
                    preflight.evaluate(0, 0, 0, root=root)
                (root / path).write_text(body)


if __name__ == "__main__":
    run(11)
