"""Require exact passing provider receipts, correct marker ownership and restricted outputs."""
from hashlib import sha256
import json
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
import unittest
import xml.etree.ElementTree as ET

from capacity import rehearse
from control_runner import run
from test_capacity_compare import REVISION, sample

BUILD = {"commit": REVISION, "runId": "123", "runAttempt": "1"}
PG, SQL = "PostgreSql", "SqlServer"


def receipt(provider=PG, *, full=False, population=False):
    doc = sample(provider)["stages"]
    rows = (dict(Users=100000, Applications=5000, Policies=5000, Tokens=10000, Events=990000) if population else
            dict(Users=257, Applications=27, Policies=27, Tokens=54, Events=5346))
    doc["DATASET"] = {"rows": rows, "migrations": 42, "engine": "18.6" if provider == PG else "16.0.4295"}
    doc["RETAINED"] = rows
    doc["REPLAY_RETAINED"] = rows
    doc["DATASET"]["budget"] = {
        "Expected": dict(Tokens=rows["Tokens"], Authorizations=0, Requests=0, LiveRequests=0, MachineTokens=0),
        "Samples": [dict(LockTicks=1, FirstTicks=2, SecondTicks=3, CleanupTicks=4, FirstReads=5, SecondReads=5)
                    for _ in range(6)],
        "Resources": dict(doc["MIXED"]["resources"], ElapsedTicks=60),
        "Plans": [dict(Query=i, Plan=dict(Rows=rows, Operators=2, Scans=1, Seeks=0, Sorts=0,
                                         MaxExecutions=1, MaxOperatorRows=54))
                  for i, rows in enumerate((1, 1, 0))],
    }
    names, owners = rehearse.expected(provider, full)
    root = ET.Element("TestRun")
    summary = ET.SubElement(root, "ResultSummary", outcome="Completed")
    empty = "failed error timeout aborted inconclusive passedButRunAborted notRunnable notExecuted disconnected warning completed inProgress pending"
    count = str(len(names))
    ET.SubElement(summary, "Counters", total=count, passed=count, executed=count, **{k: "0" for k in empty.split()})
    results = ET.SubElement(root, "Results")
    definitions = ET.SubElement(root, "TestDefinitions")
    entries = ET.SubElement(root, "TestEntries")
    for i, name in enumerate(sorted(names)):
        ids = {"testId": f"test-{i}", "executionId": f"execution-{i}"}
        row = ET.SubElement(results, "UnitTestResult", testName=name, outcome="Passed", **ids)
        definition = ET.SubElement(definitions, "UnitTest", name=name, id=ids["testId"])
        ET.SubElement(definition, "Execution", id=ids["executionId"])
        ET.SubElement(entries, "TestEntry", **ids)
        lines = ["private <canary> & diagnostics"] + [
            f"CAPACITY_{key} {json.dumps(doc[key])}" for key in sorted(owners.get(name, []))]
        ET.SubElement(ET.SubElement(row, "Output"), "StdOut").text = "\n".join(lines)
    return root


def save(root, path):
    root.set("xmlns", "urn:trx")
    ET.ElementTree(root).write(path, encoding="utf-8")


class RehearsalTests(unittest.TestCase):
    def setUp(self):
        directory = TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)
        self.trx = self.root / "Administrator.trx"

    def reject(self, root):
        save(root, self.trx)
        with self.assertRaises(ValueError):
            rehearse.extract(self.trx, PG, REVISION, full=False)

    def reject_dataset(self, change):
        root = receipt()
        output = next(o for o in root.findall(".//StdOut") if "CAPACITY_DATASET" in o.text)
        prefix, marker, body = output.text.partition("CAPACITY_DATASET ")
        data = json.loads(body)
        change(data)
        output.text = prefix + marker + json.dumps(data)
        self.reject(root)

    def test_Given_ExactProviderCases_When_Extracting_Then_OnlyAllowlistedFieldsSurvive(self):
        runs = {}
        for provider in (PG, SQL):
            save(receipt(provider), self.trx)
            runs[provider] = rehearse.extract(self.trx, provider, REVISION, full=False)
            self.assertEqual(dict(sample(provider), format=2, dataset=rehearse.compare.SMALL), runs[provider][0])
        folder = self.root / "exports"
        rehearse.publish(runs, folder, {"commit": REVISION})
        self.assertEqual({"PostgreSql.json", "SqlServer.json", "comparison.json"}, {p.name for p in folder.iterdir()})
        for path in folder.iterdir():
            self.assertNotIn("canary", path.read_text())
        self.assertFalse(json.loads((folder / "comparison.json").read_bytes())["reference_measured"])

    def test_Given_PublishedRehearsal_When_Rechecking_Then_DigestsAndDiagnosticScopeAgree(self):
        folder = rehearse.ROOT / "specs/078-capacity-evidence"
        findings = (folder / "findings.md").read_text(encoding="utf-8")
        runs = []
        for provider in (PG, SQL):
            path = folder / "results" / (provider + ".json")
            export = rehearse.evidence.load(path, rehearse.compare.MAX_BYTES)
            self.assertEqual(rehearse.encode(export), path.read_bytes())
            self.assertIn(sha256(path.read_bytes()).hexdigest(), findings)
            runs.append(export)
        revision = runs[0]["revision"]
        self.assertIn(revision, findings)
        report = rehearse.compare.compare(*runs, revision)
        self.assertFalse(report["reference_measured"])
        for engine in report["providers"].values():
            self.assertEqual(2, sum(row["errors"] for row in engine["traffic"]["OVERLOAD"]["streams"]))

    def test_Given_FailedOrSubstitutedReceipt_When_Extracting_Then_RejectEvenWithMarkers(self):
        self.reject(receipt(SQL))
        for node, field, value in (("UnitTestResult", "outcome", "Failed"), ("Counters", "notExecuted", "1"),
                                   ("ResultSummary", "outcome", "Failed"), ("TestEntry", "testId", "unrelated")):
            root = receipt()
            root.find(".//" + node).set(field, value)
            self.reject(root)

    def test_Given_ConflictingMarkers_When_Extracting_Then_RequireOnlyTheirOwnPassingOutput(self):
        for override in ("", "CAPACITY_FAKE {}", "CAPACITY_MIXED {}", "CAPACITY_REPLAY {}"):
            root = receipt()
            outputs = root.findall(".//StdOut")
            traffic = next(o for o in outputs if "CAPACITY_MIXED" in o.text)
            traffic.text = traffic.text + "\n" + override if override else ""
            self.reject(root)
        root = receipt()
        first, second = root.findall(".//StdOut")[:2]
        first.text, second.text = second.text, first.text
        self.reject(root)

    def test_Given_DuplicatePropertiesOrMalformedNumbers_When_Reading_Then_Reject(self):
        for replacement in ('{"reads":12,', '{"unknown":NaN,', '[', '{"reads":true,'):
            root = receipt()
            stdout = next(o for o in root.findall(".//StdOut") if "CAPACITY_PERMISSION" in o.text)
            stdout.text = stdout.text.replace("CAPACITY_PERMISSION {", "CAPACITY_PERMISSION " + replacement)
            self.reject(root)

    def test_Given_InvalidBudgetSeries_When_Extracting_Then_RejectIncompleteOrInconsistentSamples(self):
        for change in (lambda data: data.pop("budget"),
                       lambda data: data["budget"]["Samples"].pop(),
                       lambda data: data["budget"]["Samples"][0].update(FirstReads=6),
                       lambda data: data["budget"]["Samples"][-1].update(SecondReads=True),
                       lambda data: data["budget"]["Expected"].update(MachineTokens=1),
                       lambda data: data["budget"]["Resources"].update(ElapsedTicks=59),
                       lambda data: data["budget"]["Resources"].update(Complete=False)):
            self.reject_dataset(change)

    def test_Given_InvalidBudgetPlans_When_Extracting_Then_RejectMissingOrImpossibleCounters(self):
        for change in (lambda plans: plans.pop(),
                       lambda plans: plans.reverse(),
                       lambda plans: plans.__setitem__(slice(0, 2), plans[1::-1]),
                       lambda plans: plans[1].update(Query=0),
                       lambda plans: plans[0]["Plan"].update(MaxOperatorRows=0),
                       lambda plans: plans[1]["Plan"].update(Scans=3),
                       lambda plans: plans[2]["Plan"].update(MaxExecutions=False),
                       lambda plans: plans[2]["Plan"].update(Text="canary")):
            self.reject_dataset(lambda data: change(data["budget"]["Plans"]))

    def test_Given_DifferentTrafficHistory_When_Extracting_Then_RejectBeforeExport(self):
        changed = dict(rehearse.compare.SMALL, Tokens=53)
        for replacement in ("", "CAPACITY_RETAINED {}", f"CAPACITY_RETAINED {json.dumps(changed)}"):
            root = receipt()
            output = next(o for o in root.findall(".//StdOut") if "CAPACITY_RETAINED" in o.text)
            output.text = "\n".join(replacement if line.startswith("CAPACITY_RETAINED ") else line
                                    for line in output.text.splitlines())
            self.reject(root)

    def test_Given_PopulationReceipts_When_OptingIn_Then_ReportTheActualProfileOnlyLocally(self):
        runs = {}
        for provider in (PG, SQL):
            save(receipt(provider, population=True), self.trx)
            with self.assertRaises(ValueError):
                rehearse.extract(self.trx, provider, REVISION, full=False)
            runs[provider] = rehearse.extract(self.trx, provider, REVISION, full=False, population=True)
        out = self.root / "pair"
        rehearse.publish(runs, out, BUILD)
        report = json.loads((out / "comparison.json").read_bytes())
        self.assertEqual(990000, report["dataset"]["Events"])
        self.assertFalse(report["reference_measured"])
        save(receipt(full=True, population=True), self.trx)
        for population in (False, True):
            with self.assertRaises(ValueError):
                rehearse.extract(self.trx, PG, REVISION, full=True, population=population)

    def test_Given_ConflictingPopulation_When_Pairing_Then_RejectPartialOrMixedHistory(self):
        runs = {}
        for provider in (PG, SQL):
            save(receipt(provider, population=provider == SQL), self.trx)
            runs[provider] = rehearse.extract(self.trx, provider, REVISION, full=False, population=provider == SQL)
        with self.assertRaises(ValueError):
            rehearse.publish(runs, self.root / "mixed", BUILD)
        self.assertFalse((self.root / "mixed").exists())
        for marker in ("CAPACITY_RETAINED ", "CAPACITY_REPLAY_RETAINED ", "CAPACITY_DATASET "):
            root = receipt(population=True)
            output = next(o for o in root.findall(".//StdOut") if marker in o.text)
            output.text = output.text.replace('"Events": 990000', '"Events": 5346')
            save(root, self.trx)
            with self.assertRaises(ValueError):
                rehearse.extract(self.trx, PG, REVISION, full=False, population=True)
        self.reject_dataset(lambda data: data["budget"]["Expected"].update(Tokens=10000))

    def test_Given_JustCapacityCases_When_CapturingHostedRun_Then_RejectPartialBootstrap(self):
        save(receipt(), self.trx)
        with self.assertRaises(ValueError):
            rehearse.extract(self.trx, PG, REVISION, full=True)

    def test_Given_CapturedRun_When_ReceiptOrAttemptChanges_Then_RejectBeforePairing(self):
        label = "administrator-PostgreSql-bootstrap"
        report = self.root / "tests" / label / "Administrator.trx"
        report.parent.mkdir(parents=True)
        save(receipt(full=True), report)
        coverage = self.root / "coverage"
        coverage.mkdir()
        (coverage / (label + ".identity.json")).write_text(json.dumps({"cell": label, "build": BUILD}))
        captured = rehearse.capture(self.root, PG, BUILD, verify=False)
        self.assertEqual(captured, rehearse.capture(self.root, PG, BUILD, verify=True))
        with self.assertRaises(ValueError):
            rehearse.capture(self.root, PG, dict(BUILD, runAttempt="2"), verify=True)
        report.write_bytes(report.read_bytes() + b"\n")
        with self.assertRaises(ValueError):
            rehearse.capture(self.root, PG, BUILD, verify=True)

    def test_Given_DifferentSchemas_When_Publishing_Then_KeepDestinationAbsent(self):
        runs = {p: (sample(p), {"migrations": i}) for i, p in enumerate((PG, SQL), start=1)}
        with self.assertRaises(ValueError):
            rehearse.publish(runs, self.root / "exports", BUILD)
        self.assertFalse((self.root / "exports").exists())

    def test_Given_InvalidPrivateXml_When_Invoking_Then_EmitOnlyFixedError(self):
        self.trx.write_bytes(b'<!DOCTYPE private><TestRun/>')
        result = subprocess.run([sys.executable, "-m", "scripts.capacity.rehearse", "local", "--postgres", str(self.trx),
                                 "--sql-server", str(self.trx), "--output", str(self.root), "--revision", REVISION],
                                cwd=Path(__file__).resolve().parents[1], capture_output=True, text=True, timeout=15)
        self.assertEqual(2, result.returncode)
        self.assertEqual("Capacity rehearsal evidence could not be verified.", result.stderr.strip())
        self.assertFalse(result.stdout)


if __name__ == "__main__":
    run(14)
