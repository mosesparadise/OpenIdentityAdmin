"""Account for one closed UTC month of service monitoring at millisecond resolution."""
import argparse
import calendar
from datetime import datetime, timezone
import json
from pathlib import Path
import re

from . import evidence

DAY_MS = 86_400_000
MAX_INTERVALS = 50_000
MAX_BYTES = 4 * 1024 * 1024
PARTS_PER_MILLION = 1_000_000
DOWNTIME_DIVISOR = 1000
FIELDS = {"format", "month", "deployment", "intervals"}


def require(condition):
    if not condition:
        raise ValueError("Invalid service observation")


def window(month):
    require(type(month) is str and re.fullmatch(r"[0-9]{4}-(0[1-9]|1[0-2])", month))
    year, number = map(int, month.split("-"))
    require(year >= 1970)
    start = datetime(year, number, 1, tzinfo=timezone.utc)
    require(start < datetime.now(timezone.utc).replace(day=1, hour=0, minute=0, second=0, microsecond=0))
    first = calendar.timegm(start.utctimetuple()) * 1000
    return first, first + DAY_MS * calendar.monthrange(year, number)[1]


def coverage(intervals, first, end):
    """Account for missing time and contiguous unknown runs even across explicit gap records."""
    require(type(intervals) is list and len(intervals) <= MAX_INTERVALS)
    cursor = first
    last_known_end = first
    up = down = longest_gap = 0
    for row in intervals:
        require(type(row) is dict and set(row) == {"start_ms", "end_ms", "state"})
        start, stop, state = row["start_ms"], row["end_ms"], row["state"]
        require(type(start) is int and type(stop) is int and cursor <= start < stop <= end)
        require(state in ("up", "down", "unknown"))
        cursor = stop
        if state == "unknown":
            continue
        longest_gap = max(longest_gap, start - last_known_end)
        last_known_end = stop
        if state == "up":
            up += stop - start
        else:
            down += stop - start
    return up, down, max(longest_gap, end - last_known_end)


def evaluate(document, month, deployment):
    """A gap blocks success. A known overrun is decisive even if every gap was healthy."""
    require(type(document) is dict and set(document) == FIELDS)
    require(type(document["format"]) is int and document["format"] == 1)
    require(type(deployment) is int and 0 < deployment <= 2**63 - 1)
    require(type(document["deployment"]) is int and document["deployment"] == deployment)
    require(document["month"] == month)
    first, end = window(month)
    up, down, longest = coverage(document["intervals"], first, end)
    duration = end - first
    unknown = duration - up - down
    budget = duration // DOWNTIME_DIVISOR
    verdict = "over-budget" if down > budget else "incomplete" if unknown else "within-budget"
    return {"month": month, "month_ms": duration, "up_ms": up, "down_ms": down, "unknown_ms": unknown,
            "longest_gap_ms": longest, "budget_ms": budget, "remaining_ms": budget - down,
            "lower_ppm": up * PARTS_PER_MILLION // duration,
            "upper_ppm": (up + unknown) * PARTS_PER_MILLION // duration, "verdict": verdict}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("export", type=Path)
    parser.add_argument("--month", required=True)
    parser.add_argument("--deployment", required=True, type=int)
    parser.add_argument("--sha256", required=True)
    args = parser.parse_args()
    try:
        data = evidence.load(args.export, MAX_BYTES, expected_digest=args.sha256)
        report = evaluate(data, args.month, args.deployment)
    except ValueError:
        parser.exit(2, "Monthly monitoring evidence could not be verified.\n")
    print(json.dumps(report, sort_keys=True))
    return 0 if report["verdict"] == "within-budget" else 1


if __name__ == "__main__":
    raise SystemExit(main())
