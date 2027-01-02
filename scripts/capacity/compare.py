"""Cross-check paired M09-C short diagnostics. Never grade a deployment or a reference run."""
import argparse
import json
from pathlib import Path
import re

from . import evidence

ENGINES = ("PostgreSql", "SqlServer")
SMALL = {"Users": 257, "Applications": 27, "Policies": 27, "Tokens": 54, "Events": 5346}
POPULATION = {"Users": 100_000, "Applications": 5_000, "Policies": 5_000, "Tokens": 10_000, "Events": 990_000}
STAGES = {"READS": (0,), "EXCHANGE": (1,), "MIXED": (0, 1), "OVERLOAD": (0, 1), "RECOVERY": (0, 1)}
PROCESS = "CpuTicks AllocatedBytes Gen0 Gen1 Gen2 InitialWorkingSetBytes FinalWorkingSetBytes"
POSTGRES = "BlockReads BlockHits TempBytes Deadlocks"
SQL_SERVER = "FileReadBytes FileWriteBytes ReadStallMs WriteStallMs"
STREAM = ("Phase Stream Seconds Offered Started Completed Successful CompletedInWindow SuccessfulInWindow "
          "Outcomes Scheduled Service SuccessfulScheduled Missed Errors SuccessfulPerSecond BelowLimits")
MAX_BYTES = 64 * 1024
SECOND = 10_000_000
TIMEOUT = 10 * SECOND
LIMIT = SECOND // 2
MAXIMUM = 2**63 - 1


def require(condition):
    if not condition:
        raise ValueError("Inconsistent diagnostic evidence")


def fields(value, names):
    require(type(value) is dict and set(value) == set(names.split()))


def number(value, minimum=0, maximum=MAXIMUM):
    require(type(value) is int and minimum <= value <= maximum)
    return value


def latency(value, count, limit):
    fields(value, "Count P50 P95 P99")
    require(number(value["Count"]) == count)
    low, high, tail = (number(value[key], maximum=limit) for key in ("P50", "P95", "P99"))
    # In a phase of one or two completions, the nearest ranks are the minimum and maximum.
    require(low <= high == tail and (count == 2 or low == high))
    return low, high


def stream(row, stage, elapsed):
    fields(row, STREAM)
    phase, operation = number(row["Phase"], 0, 1), number(row["Stream"], 0, 1)
    require(all(number(row[key]) == 2 for key in ("Seconds", "Offered", "Started", "Completed")))
    throttled = int(stage == "OVERLOAD" and operation == 1)
    successes = 2 - throttled
    expected = {"Success": successes}
    if throttled:
        expected["Throttled"] = 1
    require(row["Outcomes"] == expected and all(type(n) is int for n in row["Outcomes"].values()))
    require(number(row["Successful"]) == successes and number(row["Errors"]) == throttled)
    require(number(row["Missed"]) == 0)
    completed = number(row["CompletedInWindow"], 0, 2)
    timely = number(row["SuccessfulInWindow"], 0, successes)
    require(0 <= completed - timely <= throttled)
    require(type(row["SuccessfulPerSecond"]) in (int, float) and row["SuccessfulPerSecond"] == timely / 2)
    scheduled = latency(row["Scheduled"], 2, elapsed)
    service = latency(row["Service"], 2, TIMEOUT - 1)
    successful = latency(row["SuccessfulScheduled"], successes, elapsed)
    # Driver admission closes at the next slot. Each ordered service time must lie within that lag.
    require(all(0 <= total - work < SECOND for work, total in zip(service, scheduled)))
    require(successful[0] in scheduled if throttled else successful == scheduled)
    # Only the second exchange succeeds during overload. Check all timing facts in one ordering.
    remaining = elapsed - phase * 2 * SECOND
    require(any(completed == int(first < 2 * SECOND) + int(last < SECOND)
                and max(first, SECOND + last) <= remaining
                and (not throttled or last == successful[0] and timely == int(last < SECOND))
                for first, last in (scheduled, scheduled[::-1])))
    require(row["BelowLimits"] is (not throttled and scheduled[1] < LIMIT))
    return (phase, operation), {"scheduled_p95_ticks": scheduled[1], "service_p95_ticks": service[1],
                                "successful_in_window": timely, "errors": throttled, "below_limits": row["BelowLimits"]}


def resources(source, provider, *, minimum_ticks=4 * SECOND):
    fields(source, "Runtime Processors ElapsedTicks ProbeTicks Process Storage Complete")
    require(source["Complete"] is True)
    require(type(source["Runtime"]) is str and re.fullmatch(r"10\.0\.[1-9][0-9]{0,2}", source["Runtime"]))
    number(source["Processors"], 1)
    number(source["ProbeTicks"])
    elapsed = number(source["ElapsedTicks"], minimum_ticks)
    process = source["Process"]
    fields(process, PROCESS)
    for key, value in process.items():
        number(value, 1 if key.endswith("WorkingSetBytes") else 0)
    storage = source["Storage"]
    fields(storage, POSTGRES + " " + SQL_SERVER)
    active = (POSTGRES if provider == ENGINES[0] else SQL_SERVER).split()
    for key, value in storage.items():
        if key in active:
            number(value)
        else:
            require(value is None)
    return elapsed


def stage_report(stage, reading, provider):
    fields(reading, "report resources")
    elapsed = resources(reading["resources"], provider)
    report = reading["report"]
    fields(report, "Limit Peak TimeoutTicks ReferenceSchedule Drained Cancelled SecurityFailure Streams MeetsNumericalTargets")
    require(report["Drained"] is True and all(report[k] is False for k in
            ("ReferenceSchedule", "Cancelled", "SecurityFailure", "MeetsNumericalTargets")))
    require(number(report["Limit"]) == 8 and number(report["TimeoutTicks"]) == TIMEOUT)
    expected = {(phase, op) for phase in (0, 1) for op in STAGES[stage]}
    peak = number(report["Peak"], len(STAGES[stage]), len(expected) * 2)
    rows = report["Streams"]
    require(type(rows) is list and len(rows) == len(expected))
    groups = dict(stream(row, stage, elapsed) for row in rows)
    require(set(groups) == expected)
    return {"peak": peak, "resources": reading["resources"],
            "streams": [{"phase": phase, "stream": op, **groups[phase, op]} for phase, op in sorted(groups)]}


def authority(data):
    withdrawal, permission, replay = (data[key] for key in ("WITHDRAWAL", "PERMISSION", "REPLAY"))
    fields(withdrawal, "revokeTicks disableTicks reads")
    fields(permission, "permissionTicks reads")
    fields(replay, "codeReads codePublished codeUnavailable refreshReads refreshPublished refreshUnavailable")
    require(number(withdrawal["reads"]) == 24 and number(permission["reads"]) == 12)
    for duration in (withdrawal["revokeTicks"], withdrawal["disableTicks"], permission["permissionTicks"]):
        number(duration, 1, 5 * SECOND)
    for kind, maximum in (("code", 2), ("refresh", 1)):
        require(number(replay[kind + "Reads"]) == 12)
        published = number(replay[kind + "Published"], 0, 1)
        number(replay[kind + "Unavailable"], 0, maximum - published)
    return {"withdrawal": withdrawal, "permission": permission, "replay": replay}


def validate(document, provider, revision):
    require(type(document) is dict)
    version = number(document.get("format"), 1, 2)
    fields(document, "format revision provider stages" + (" dataset" if version == 2 else ""))
    require(document["provider"] == provider and document["revision"] == revision)
    if version == 2:
        counts = document["dataset"]
        require(counts in (SMALL, POPULATION) and all(type(n) is int for n in counts.values()))
    data = document["stages"]
    require(type(data) is dict and set(data) == set(STAGES) | {"WITHDRAWAL", "PERMISSION", "REPLAY"})
    reports = {stage: stage_report(stage, data[stage], provider) for stage in STAGES}
    require(len({(item["resources"]["Runtime"], item["resources"]["Processors"]) for item in reports.values()}) == 1)
    return {"traffic": reports, **authority(data)}


def compare(postgres, sql_server, revision):
    require(type(revision) is str and re.fullmatch("[0-9a-f]{40}", revision))
    runs = {key: validate(doc, key, revision) for key, doc in zip(ENGINES, (postgres, sql_server))}
    require(len({run["traffic"]["MIXED"]["resources"]["Runtime"] for run in runs.values()}) == 1)
    require(postgres["format"] == sql_server["format"])
    result = {"scope": "diagnostic", "reference_measured": False, "providers": runs}
    if postgres["format"] == 2:
        require(postgres["dataset"] == sql_server["dataset"])
        result["dataset"] = postgres["dataset"]
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--revision", required=True)
    parser.add_argument("--postgres", type=Path, required=True)
    parser.add_argument("--postgres-sha256", required=True)
    parser.add_argument("--sql-server", type=Path, required=True)
    parser.add_argument("--sql-server-sha256", required=True)
    args = parser.parse_args()
    try:
        postgres = evidence.load(args.postgres, MAX_BYTES, expected_digest=args.postgres_sha256)
        sql_server = evidence.load(args.sql_server, MAX_BYTES, expected_digest=args.sql_server_sha256)
        report = compare(postgres, sql_server, args.revision)
    except ValueError:
        parser.exit(2, "Paired diagnostic evidence could not be verified.\n")
    print(json.dumps(report, sort_keys=True))


if __name__ == "__main__":
    main()
