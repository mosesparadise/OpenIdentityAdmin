"""Independent controls for monthly uptime, unknown periods and evidence identity."""
from hashlib import sha256
import json
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
import unittest

from capacity import availability as metric, evidence
from control_runner import run

MONTH = "2024-04"
START, END = 1711929600000, 1714521600000
DURATION = END - START


def span(start, end, state="up"):
    return {"start_ms": start, "end_ms": end, "state": state}


def sample(*rows):
    return {"format": 1, "month": MONTH, "deployment": 7, "intervals": list(rows)}


def evaluate(*rows):
    return metric.evaluate(sample(*rows), MONTH, 7)


class AvailabilityTests(unittest.TestCase):
    def test_Given_ClosedMonths_When_ReadingBudgets_Then_CalendarLengthDeterminesExactLimit(self):
        for month, limit in (("2023-02", 2419200), ("2024-02", 2505600), (MONTH, 2592000), ("2024-12", 2678400)):
            start, end = metric.window(month)
            self.assertEqual(limit * 1000, end - start)
            for delta in (-1, 0, 1):
                edge = start + limit + delta
                data = dict(sample(span(start, edge, "down"), span(edge, end)), month=month)
                report = metric.evaluate(data, month, 7)
                self.assertEqual(limit, report["budget_ms"])
                self.assertEqual(-delta, report["remaining_ms"])
                self.assertEqual("over-budget" if delta > 0 else "within-budget", report["verdict"])
                self.assertEqual(report["lower_ppm"], report["upper_ppm"])
        self.assertEqual((START, END), metric.window(MONTH))
        self.assertEqual(metric.window("2025-01")[0], metric.window("2024-12")[1])

    def test_Given_AdjacentSpans_When_CoverageComplete_Then_FullMonthIsDenominator(self):
        result = evaluate(span(START, START + 1), span(START + 1, END))
        self.assertEqual(0, result["longest_gap_ms"])
        self.assertEqual(1000000, result["lower_ppm"])
        self.assertEqual(0, evaluate(span(START, END, "down"))["upper_ppm"])

    def test_Given_LeadingInternalAndTrailingGaps_When_Combining_Then_CoalesceUnknownDurations(self):
        result = evaluate(span(START + 2, START + 4), span(START + 6, START + 15, "unknown"),
                          span(START + 18, START + 20, "down"), span(START + 20, END - 7))
        self.assertEqual("incomplete", result["verdict"])
        self.assertEqual(23, result["unknown_ms"])
        self.assertEqual(14, result["longest_gap_ms"])
        self.assertEqual(2, result["down_ms"])
        self.assertEqual(DURATION, sum(result[key] for key in ("up_ms", "down_ms", "unknown_ms")))

    def test_Given_MissingMonth_When_Grading_Then_NoInferredAvailability(self):
        for result in (evaluate(), evaluate(span(START, END, "unknown"))):
            self.assertEqual((0, 1000000, DURATION, "incomplete"),
                             tuple(result[k] for k in ("lower_ppm", "upper_ppm", "unknown_ms", "verdict")))
        self.assertEqual("incomplete", evaluate(span(START, END - 1))["verdict"])

    def test_Given_ExhaustedBudget_When_GapsRemain_Then_KeepKnownFailure(self):
        self.assertEqual("incomplete", evaluate(span(START, START + 2592000, "down"))["verdict"])
        self.assertEqual("over-budget", evaluate(span(START, START + 2592001, "down"))["verdict"])

    def test_Given_InvalidOrExcessIntervals_When_Checking_Then_Reject(self):
        first = span(START, START + 2)
        for rows in ([first, first], [first, span(START + 1, END)], [span(END - 1, END), first],
                     [span(START - 1, START)], [span(START, END + 1)], [span(START, START)], [span(END, START)],
                     [span(START, END, "maintenance")], [span(START, END, [])], [span(float(START), END)],
                     [dict(first, secret="private")], [None], [first] * (metric.MAX_INTERVALS + 1), None):
            with self.assertRaises(ValueError):
                metric.evaluate(dict(sample(), intervals=rows), MONTH, 7)

    def test_Given_OpenOrMismatchedObservation_When_Reading_Then_Reject(self):
        for month in ("2024-4", "2024-00", "2024-13", "9999-12", None):
            with self.assertRaises(ValueError):
                metric.evaluate(dict(sample(), month=month), month, 7)
        for change in ({"format": True}, {"month": "2024-05"}, {"deployment": 8}, {"deployment": 7.0}, {"raw": None}):
            with self.assertRaises(ValueError):
                metric.evaluate(dict(sample(), **change), MONTH, 7)
        with self.assertRaises(ValueError):
            metric.evaluate(dict(sample(), month="1970-01", intervals=[span(False, 1)]), "1970-01", 7)

    def test_Given_AmbiguousOrOversizedExport_When_Loading_Then_Reject(self):
        with TemporaryDirectory() as root:
            path = Path(root, "monitor")
            for data in (b'{"state":"up","state":"down"}', b'{}' + b' ' * metric.MAX_BYTES, b'\xff'):
                path.write_bytes(data)
                with self.assertRaises(ValueError):
                    evidence.load(path, metric.MAX_BYTES)
            link = Path(root, "link")
            link.symlink_to(path)
            with self.assertRaises(ValueError):
                evidence.load(link, metric.MAX_BYTES)

    def test_Given_MonitorFile_When_Invoking_Then_BindExactBytesAndReturnSafeStatus(self):
        with TemporaryDirectory() as root:
            path = Path(root, "private")
            for data, status in ((sample(span(START, END)), 0), (sample(), 1), (sample(span(START, END, "down")), 1),
                                 (dict(sample(), private="private"), 2), (sample(), 2)):
                raw = json.dumps(data).encode()
                path.write_bytes(raw)
                digest = "0" * 64 if status == 2 and data == sample() else sha256(raw).hexdigest()
                result = subprocess.run([sys.executable, "-m", "scripts.capacity.availability", str(path), "--month", MONTH,
                                         "--deployment", "7", "--sha256", digest], capture_output=True, text=True,
                                        timeout=10, cwd=Path(__file__).resolve().parents[1])
                self.assertEqual(status, result.returncode)
                self.assertNotIn("private", result.stdout + result.stderr)
                if status != 2:
                    self.assertEqual(MONTH, json.loads(result.stdout)["month"])


if __name__ == "__main__":
    run(9)
