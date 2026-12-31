#!/usr/bin/env python3
"""Reject absent/under-covered first-party modules in merged Cobertura evidence."""
import argparse
from decimal import Decimal, InvalidOperation
import json
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET

parser = argparse.ArgumentParser()
parser.add_argument("report", type=Path)
args = parser.parse_args()
root = Path(__file__).resolve().parents[1]
policy = json.loads((root / "eng/coverage-policy.json").read_text())
try:
    report = ET.parse(args.report).getroot()
    if report.tag != "coverage" or len(report.findall("./packages")) != 1:
        raise ValueError("unexpected coverage structure")
except (ET.ParseError, OSError, ValueError, LookupError):
    print("FAIL invalid coverage document")
    sys.exit(1)
packages = {}
for node in report.findall("./packages/package"):
    module = node.get("name", "").removesuffix(".dll")
    if not module or module in packages:
        print("FAIL missing or duplicate module")
        sys.exit(1)
    packages[module] = node


def rate(package, key):
    raw = package.attrib[key]
    if not re.fullmatch(r"(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?", raw):
        raise ValueError("invalid rate syntax")
    value = Decimal(raw)
    if not value.is_finite() or not 0 <= value <= 1:
        raise ValueError("invalid coverage rate")
    return value


minimum_lines = Decimal(str(policy["minimumLineCoverage"]))
minimum_branches = Decimal(str(policy["minimumBranchCoverage"]))
failed = False
for name in policy["requiredModules"]:
    package = packages.get(name)
    if package is None:
        print(f"FAIL {name}: no execution evidence (including child processes)")
        failed = True
        continue
    try:
        lines, branches = rate(package, "line-rate"), rate(package, "branch-rate")
    except (KeyError, InvalidOperation, ValueError):
        print(f"FAIL {name}: invalid coverage rate")
        failed = True
        continue
    passed = lines >= minimum_lines and branches >= minimum_branches
    print(f"{'PASS' if passed else 'FAIL'} {name}: lines {lines:.1%}; branches {branches:.1%}")
    failed |= not passed
sys.exit(1 if failed else 0)
