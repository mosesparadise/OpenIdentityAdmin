"""Capacity bounds must never confer benchmark approval."""
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from capacity import preflight
from control_runner import run


class PreflightTests(unittest.TestCase):
    def test_Given_ReviewedPolicy_When_Empty_Then_EachLimitSeparatelyBlocksReferenceDemand(self):
        result = preflight.evaluate(0, 0)
        self.assertEqual("blocked", result["status"])
        self.assertEqual(1_200, result["protected_per_minute"])
        self.assertEqual(37_200, result["in_window_upper_bound"])
        self.assertEqual(20_000, result["in_window_success_upper_bound"])
        self.assertEqual(35_965, result["read_successes_required"])
        self.assertEqual(89_911, result["exchange_successes_required"])

    def test_Given_WarmStore_When_Modeling_Then_CountAllOccupiedSlotsOnceAcrossBothNodes(self):
        for tokens, grants, available in ((10_000, 0, 10_000), (19_999, 2_000, 1), (20_000, 0, 0),
                                          (20_001, 0, 0), (0, 2_001, 0)):
            result = preflight.evaluate(tokens, grants)
            self.assertEqual(available, result["retained_headroom"])
            self.assertEqual(available, result["in_window_success_upper_bound"])

    def test_Given_ExactErrorBoundary_When_Counting_Then_RequireStrictInequality(self):
        for offers, successes in ((1, 1), (999, 999), (1000, 1000), (1001, 1000), (2000, 1999)):
            self.assertEqual(successes, preflight.minimum_successes(offers))

    def test_Given_InvalidCounts_When_Evaluating_Then_RejectWithoutGuessing(self):
        for value in (-1, None, True, "0", 0.5):
            with self.assertRaises(ValueError):
                preflight.evaluate(value, 0)
            with self.assertRaises(ValueError):
                preflight.evaluate(0, value)
            with self.assertRaises(ValueError):
                preflight.minimum_successes(value)
        with self.assertRaises(ValueError):
            preflight.minimum_successes(0)

    def test_Given_ChangedWiringOrBudget_When_Evaluating_Then_RequireNewReview(self):
        with TemporaryDirectory() as directory:
            root = Path(directory)
            with self.assertRaises(FileNotFoundError):
                preflight.evaluate(0, 0, root=root)
            sources = preflight.reviewed_sources(preflight.ROOT)
            for path, body in sources.items():
                (root / path).parent.mkdir(parents=True, exist_ok=True)
                (root / path).write_text(body)
            for path, body in sources.items():
                (root / path).write_text(body + "\n")
                with self.assertRaises(ValueError):
                    preflight.evaluate(0, 0, root=root)
                (root / path).write_text(body)


if __name__ == "__main__":
    run(5)
