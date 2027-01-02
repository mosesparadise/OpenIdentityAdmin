"""Bind M09-C diagnostics to exact passing administrator test receipts on both engines."""
import argparse
from hashlib import sha256
from io import BytesIO
import json
import os
from pathlib import Path
import re
import xml.etree.ElementTree as ET

from . import compare, evidence

if __package__ == "capacity":
    from administrator_inventory import load_inventory
    from test_selection import require_lifecycle_execution
else:
    from ..administrator_inventory import load_inventory
    from ..test_selection import require_lifecycle_execution

ROOT = Path(__file__).resolve().parents[2]
MAX_TRX = 16 * 1024 * 1024
BOOTSTRAP = "IdentityPlatform.Administrator.Tests.Features.Bootstrap."
MARKERS = {"CapacityDatasetTests": {"DATASET"}, "CapacityReplayTests": {"REPLAY", "REPLAY_RETAINED"},
           "CapacityTrafficTests": set(compare.STAGES) | {"WITHDRAWAL", "PERMISSION", "RETAINED"}}
VERSIONS = {"PostgreSql": r"18\.[0-9]{1,3}", "SqlServer": r"16\.0\.[0-9]{3,5}(?:\.[0-9]{1,4})?"}


def require(condition):
    if not condition:
        raise ValueError("Incomplete diagnostic rehearsal")


def expected(provider, full):
    inventory = load_inventory(ROOT / "eng/administrator-test-matrix.json")
    names = {name for name in inventory[provider] if name.startswith(BOOTSTRAP)}
    sources = {}
    for group in MARKERS:
        name, = [name for name in names if name.startswith(BOOTSTRAP + group + ".")]
        sources[name] = MARKERS[group]
    return (names if full else set(sources)), sources


def markers(root, sources):
    """Only admit markers from the single owning result's standard output."""
    stages = {}
    for row in root.findall("./{*}Results/{*}UnitTestResult"):
        allowed = sources.get(row.get("testName"), set())
        outputs = row.findall("./{*}Output/{*}StdOut")
        require(not allowed or len(outputs) == 1)
        found = set()
        for element in outputs:
            require(not len(element))
            for line in (element.text or "").splitlines():
                if not line.strip().startswith("CAPACITY_"):
                    continue
                key, separator, raw = line.strip().removeprefix("CAPACITY_").partition(" ")
                require(separator and key in allowed and key not in stages and len(raw) <= compare.MAX_BYTES)
                stages[key] = evidence.decode(raw)
                found.add(key)
        require(found == allowed)
    require(set(stages) == set().union(*MARKERS.values()))
    return stages


def encode(value):
    return (json.dumps(value, sort_keys=True, separators=(",", ":"), allow_nan=False) + "\n").encode()


def check_plans(plans):
    """Require authorization, retained token and non-access results without pinning optimizer choices."""
    roots = (1, 1, 0)
    require(type(plans) is list and len(plans) == len(roots))
    for query, (entry, rows) in enumerate(zip(plans, roots)):
        compare.fields(entry, "Query Plan")
        require(compare.number(entry["Query"]) == query)
        plan = entry["Plan"]
        compare.fields(plan, "Rows Operators Scans Seeks Sorts MaxExecutions MaxOperatorRows")
        require(compare.number(plan["Rows"]) == rows)
        operators = compare.number(plan["Operators"], 1)
        for name in ("Scans", "Seeks", "Sorts"):
            compare.number(plan[name], maximum=operators)
        compare.number(plan["MaxExecutions"], 1)
        compare.number(plan["MaxOperatorRows"], rows)


def check_budget(series, provider, tokens):
    """Bind the two issuer reads to the declared history, native counters and enclosing observation."""
    compare.fields(series, "Expected Samples Resources Plans")
    check_plans(series["Plans"])
    expected = series["Expected"]
    compare.fields(expected, "Tokens Authorizations Requests LiveRequests MachineTokens")
    for key, value in expected.items():
        require(compare.number(value) == (tokens if key == "Tokens" else 0))
    elapsed = compare.resources(series["Resources"], provider, minimum_ticks=1)
    samples = series["Samples"]
    require(type(samples) is list and len(samples) == 6)
    observed = 0
    for sample in samples:
        compare.fields(sample, "LockTicks FirstTicks SecondTicks CleanupTicks FirstReads SecondReads")
        for key, value in sample.items():
            if key.endswith("Reads"):
                require(compare.number(value) == 5)
            else:
                observed += compare.number(value, 1)
    require(observed <= elapsed)


def extract(path, provider, revision, *, full, population=False):
    """Check native counters, names, outcomes, definitions and execution bindings against one immutable byte snapshot."""
    require(provider in compare.ENGINES and re.fullmatch("[0-9a-f]{40}", revision))
    require(type(population) is bool and not (full and population))
    profile = compare.POPULATION if population else compare.SMALL
    raw = evidence.read_bytes(path, MAX_TRX)
    require(b"\x00" not in raw and b"<!DOCTYPE" not in raw)
    names, sources = expected(provider, full)
    require_lifecycle_execution(BytesIO(raw), {name: (name,) for name in names})
    stages = markers(ET.fromstring(raw), sources)
    dataset = stages.pop("DATASET")
    require(type(dataset) is dict and type(dataset["engine"]) is str and re.fullmatch(VERSIONS[provider], dataset["engine"]))
    for counts in (dataset["rows"], stages.pop("RETAINED"), stages.pop("REPLAY_RETAINED")):
        require(counts == profile and all(type(count) is int for count in counts.values()))
    check_budget(dataset.get("budget"), provider, profile["Tokens"])
    migrations = compare.number(dataset["migrations"], 1)
    export = {"format": 2, "dataset": dataset["rows"], "provider": provider, "revision": revision, "stages": stages}
    compare.validate(export, provider, revision)
    body = encode(export)
    require(len(body) <= compare.MAX_BYTES)
    return export, {"dataset": dataset["rows"], "engine": dataset["engine"], "migrations": migrations, "receipt_sha256": sha256(raw).hexdigest(),
                    "export_sha256": sha256(body).hexdigest()}


def capture(root, provider, build, *, verify):
    """Bind the receipt to its own CI cell before upload. Recompute after the coverage provenance gate."""
    label = f"administrator-{provider}-bootstrap"
    coverage = root / "coverage"
    identity = evidence.load(coverage / (label + ".identity.json"), MAX_TRX)
    require(identity["cell"] == label and all(identity["build"][k] == value for k, value in build.items()))
    export, facts = extract(root / "tests" / label / "Administrator.trx", provider, build["commit"], full=True)
    receipt = {"cell": label, "build": build, **facts}
    path = coverage / (label + ".capacity.json")
    if verify:
        require(encode(evidence.load(path, compare.MAX_BYTES)) == encode(receipt))
    else:
        with path.open("xb") as stream:
            stream.write(encode(receipt))
    return export, facts


def publish(runs, destination, build):
    """Publish only validated provider exports and an explicitly diagnostic comparison."""
    require(set(runs) == set(compare.ENGINES))
    require(len({facts["migrations"] for _, facts in runs.values()}) == 1)
    report = compare.compare(*(runs[key][0] for key in compare.ENGINES), build["commit"])
    require("dataset" in report and all(facts["dataset"] == report["dataset"] for _, facts in runs.values()))
    report.update(build=build, sources={key: facts for key, (_, facts) in runs.items()})
    destination.mkdir(parents=True, exist_ok=False)
    for provider, (export, _) in runs.items():
        (destination / (provider + ".json")).write_bytes(encode(export))
    (destination / "comparison.json").write_bytes(encode(report))


def ci_build():
    values = {"commit": os.environ["GITHUB_SHA"], "runId": os.environ["GITHUB_RUN_ID"],
              "runAttempt": os.environ["GITHUB_RUN_ATTEMPT"]}
    require(all(re.fullmatch("[1-9][0-9]{0,18}", values[k]) for k in ("runId", "runAttempt")))
    return values


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    modes = parser.add_subparsers(dest="mode", required=True)
    modes.add_parser("capture").add_argument("provider", choices=compare.ENGINES)
    modes.add_parser("pair")
    local = modes.add_parser("local")
    local.add_argument("--revision", required=True)
    local.add_argument("--population", action="store_true", help="Require the full historical profile on all six local leases.")
    local.add_argument("--postgres", required=True, type=Path)
    local.add_argument("--sql-server", required=True, type=Path)
    local.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    try:
        if args.mode == "local":
            runs = {key: extract(path, key, args.revision, full=False, population=args.population)
                    for key, path in zip(compare.ENGINES, (args.postgres, args.sql_server))}
            publish(runs, args.output, {"commit": args.revision, "source": "local-declaration"})
        elif args.mode == "capture":
            capture(ROOT / "artifacts", args.provider, ci_build(), verify=False)
        else:
            build = ci_build()
            runs = {key: capture(ROOT / f"artifacts/input/foundation-administrator-{key}-bootstrap", key, build, verify=True)
                    for key in compare.ENGINES}
            publish(runs, ROOT / "artifacts/coverage/capacity", build)
    except (OSError, ValueError, TypeError, RecursionError, ET.ParseError, LookupError):
        parser.exit(2, "Capacity rehearsal evidence could not be verified.\n")
    print("Verified short diagnostic evidence. Reference capacity remains unmeasured.")


if __name__ == "__main__":
    main()
