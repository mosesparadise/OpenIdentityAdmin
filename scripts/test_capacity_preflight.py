"""Capacity bounds must never confer benchmark approval."""
from pathlib import Path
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
                self.assertEqual("blocked" if available < 89_911 else "measurement-required", result["status"])
                self.assertEqual(min(90_000, available), result["in_window_success_upper_bound"])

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
    run(5)
