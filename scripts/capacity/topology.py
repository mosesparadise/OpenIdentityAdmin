"""Validate a capacity declaration against reviewed candidate inputs. Never infer deployment from it."""
import argparse
import json
import os
from pathlib import Path
import re
import subprocess

if __package__ == "capacity":
    from product_release import contents, manifest
else:
    from ..product_release import contents, manifest
from . import preflight

MAX_BYTES = 4096
GIB = 1024 ** 3
ALLOCATIONS = {"app1": (2000, 4 * GIB), "app2": (2000, 4 * GIB), "database": (4000, 16 * GIB)}
ROLES = {*ALLOCATIONS, "driver"}
ENGINE = {"PostgreSql": r"18\.(?:0|[1-9][0-9]{0,2})", "SqlServer": r"16\.0\.[1-9][0-9]{2,4}\.(?:0|[1-9][0-9]{0,4})"}
FIELDS = {"format", "revision", "digest", "build", "runtime", "provider", "engine", "layout", "nodes"}


def require(condition):
    if not condition:
        raise ValueError("Invalid capacity declaration")


def load(path):
    info = manifest.regular(path)
    require(0 < info.st_size <= MAX_BYTES)
    with path.open("rb") as stream:
        data = stream.read(MAX_BYTES + 1)
    require(len(data) == info.st_size)
    try:
        return json.loads(data.decode("utf-8"), object_pairs_hook=contents.unique)
    except (ValueError, RecursionError):
        raise ValueError("Invalid capacity declaration") from None


def classify(declaration, revision, digest):
    require(type(declaration) is dict and set(declaration) == FIELDS)
    require(type(declaration["format"]) is int and declaration["format"] == 1)
    for field in FIELDS - {"format", "nodes"}:
        require(type(declaration[field]) is str)
    require(declaration["revision"] == revision and re.fullmatch("[0-9a-f]{40}", revision))
    require(declaration["digest"] == digest and re.fullmatch("[0-9a-f]{64}", digest))
    require(declaration["build"] == "Release" and re.fullmatch(r"10\.0\.[1-9][0-9]{0,2}", declaration["runtime"]))
    provider = declaration["provider"]
    require(provider in ENGINE and re.fullmatch(ENGINE[provider], declaration["engine"]))
    require(declaration["layout"] in ("dedicated", "shared"))
    return layout(declaration["nodes"], declaration["layout"])


def layout(nodes, kind):
    require(type(nodes) is dict and set(nodes) == ROLES)
    placements = set()
    matches = kind == "dedicated"
    for role, node in nodes.items():
        require(type(node) is dict and set(node) == {"placement", "millicpu", "memory_bytes"})
        require(all(type(value) is int and 0 < value <= 2**63 - 1 for value in node.values()))
        placements.add(node["placement"])
        if role in ALLOCATIONS:
            matches &= (node["millicpu"], node["memory_bytes"]) == ALLOCATIONS[role]
    return "declared-match" if matches and len(placements) == len(ROLES) else "diagnostic"


def verify(declaration, package, revision, digest):
    result = classify(declaration, revision, digest)
    manifest.verify(package, revision, digest)
    # Compare the ten reviewed policy sources with the trusted package commit.
    for path, body in preflight.reviewed_sources(preflight.ROOT).items():
        original = subprocess.run(["git", "--no-replace-objects", "show", f"{revision}:{path.as_posix()}"],
                                  cwd=preflight.ROOT, timeout=15, capture_output=True, text=True, check=False)
        require(original.returncode == 0 and original.stdout == body)
    config = package / "issuer" / (contents.HOSTS["issuer"] + ".runtimeconfig.json")
    frameworks = contents.read(config)["runtimeOptions"]["frameworks"]
    require(sorted((entry["name"], entry["version"]) for entry in frameworks) ==
            [(name, declaration["runtime"]) for name in ("Microsoft.AspNetCore.App", "Microsoft.NETCore.App")])
    return result


def limit(path, cpu=False):
    """Return the visible cgroup v2 ceiling only. Missing, unlimited or malformed means unknown."""
    try:
        values = path.read_text(encoding="ascii").split()
        if len(values) != (2 if cpu else 1) or not all(re.fullmatch("[1-9][0-9]{0,18}", s) for s in values):
            return None
        return int(values[0]) * 1000 // int(values[1]) if cpu else int(values[0])
    except (OSError, UnicodeError):
        return None


def worker(root=Path("/sys/fs/cgroup")):
    return {"layout": "diagnostic", "quota_millicpu": limit(root / "cpu.max", True),
            "memory_max_bytes": limit(root / "memory.max"), "affinity_count": len(os.sched_getaffinity(0))}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("worker")
    check = commands.add_parser("verify")
    check.add_argument("declaration", type=Path)
    check.add_argument("package", type=Path)
    check.add_argument("--revision", required=True)
    check.add_argument("--digest", required=True)
    args = parser.parse_args()
    try:
        if args.command == "worker":
            print(json.dumps(worker(), sort_keys=True))
        else:
            print(verify(load(args.declaration), args.package, args.revision, args.digest))
    except (ValueError, TypeError, KeyError, OSError, subprocess.TimeoutExpired):
        parser.exit(2, "Capacity declaration or candidate could not be verified.\n")
