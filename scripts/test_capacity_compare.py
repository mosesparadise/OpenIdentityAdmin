"""Independent fixtures for paired diagnostic checks. No authority or transport values."""
from hashlib import sha256
import json
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
import unittest

from capacity.compare import compare
from control_runner import run

REVISION = "a" * 40


def latency(count=2, maximum=200):
    return dict(Count=count, P50=100, P95=maximum, P99=maximum)


def row(phase, operation, overload):
    limited = overload and operation == 1
    return dict(Phase=phase, Stream=operation, Seconds=2, Offered=2, Started=2, Completed=2,
                Successful=1 if limited else 2, CompletedInWindow=2, SuccessfulInWindow=1 if limited else 2,
                Outcomes={"Success": 1, "Throttled": 1} if limited else {"Success": 2},
                Scheduled=latency(), Service=latency(), SuccessfulScheduled=latency(1, 100) if limited else latency(),
                Missed=0, Errors=int(limited), SuccessfulPerSecond=0.5 if limited else 1, BelowLimits=not limited)


def observation(provider, stage, operations):
    process = dict(CpuTicks=55, AllocatedBytes=99, Gen0=1, Gen1=0, Gen2=0,
                   InitialWorkingSetBytes=150, FinalWorkingSetBytes=200)
    pg, sql = (0, None) if provider == "PostgreSql" else (None, 0)
    storage = dict(BlockReads=pg, BlockHits=pg, TempBytes=pg, Deadlocks=pg,
                   FileReadBytes=sql, FileWriteBytes=sql, ReadStallMs=sql, WriteStallMs=sql)
    resources = dict(Runtime="10.0.16", Processors=4, ElapsedTicks=40000000,
                     ProbeTicks=500, Process=process, Storage=storage, Complete=True)
    rows = [row(phase, operation, stage == "OVERLOAD") for phase in (0, 1) for operation in operations]
    report = dict(Limit=8, Peak=2, TimeoutTicks=100000000, ReferenceSchedule=False, Drained=True,
                  Cancelled=False, SecurityFailure=False, Streams=rows, MeetsNumericalTargets=False)
    return dict(report=report, resources=resources)


def sample(provider="PostgreSql"):
    streams = {"READS": [0], "EXCHANGE": [1], "MIXED": [0, 1], "OVERLOAD": [0, 1], "RECOVERY": [0, 1]}
    stages = {stage: observation(provider, stage, ops) for stage, ops in streams.items()}
    stages["WITHDRAWAL"] = dict(revokeTicks=50000000, disableTicks=100, reads=24)
    stages["PERMISSION"] = dict(permissionTicks=200, reads=12)
    stages["REPLAY"] = dict(codeReads=12, codePublished=0, codeUnavailable=2, refreshReads=12,
                            refreshPublished=0, refreshUnavailable=1)
    return dict(format=1, revision=REVISION, provider=provider, stages=stages)


class ComparisonTests(unittest.TestCase):
    def reject(self, data):
        with self.assertRaisesRegex(ValueError, "^Inconsistent diagnostic evidence$"):
            compare(data, sample("SqlServer"), REVISION)

    def test_Given_PairedEvidence_When_Comparing_Then_KeepNativeUnitsAndFailures(self):
        sql = sample("SqlServer")
        sql["stages"]["MIXED"]["resources"]["Storage"]["FileReadBytes"] = 400
        result = compare(sample(), sql, REVISION)
        self.assertFalse(result["reference_measured"])
        self.assertEqual("diagnostic", result["scope"])
        for engine, value in (("PostgreSql", None), ("SqlServer", 400)):
            info = result["providers"][engine]
            self.assertEqual(value, info["traffic"]["MIXED"]["resources"]["Storage"]["FileReadBytes"])
            self.assertEqual(2, sum(row["errors"] for row in info["traffic"]["OVERLOAD"]["streams"]))
            self.assertEqual(2, info["replay"]["codeUnavailable"])
            self.assertEqual(1, info["replay"]["refreshUnavailable"])

    def test_Given_DrainAndBoundaryLatency_When_Comparing_Then_DoNotHideMisses(self):
        data = sample()
        current = data["stages"]["MIXED"]["report"]["Streams"][-1]
        current.update(Scheduled=latency(maximum=10000000), Service=latency(maximum=10000000),
                       SuccessfulScheduled=latency(maximum=10000000),
                       SuccessfulPerSecond=0.5, SuccessfulInWindow=1, CompletedInWindow=1, BelowLimits=False)
        result = compare(data, sample("SqlServer"), REVISION)
        last = result["providers"]["PostgreSql"]["traffic"]["MIXED"]["streams"][-1]
        self.assertFalse(last["below_limits"])
        self.assertEqual(1, last["successful_in_window"])
        current.update(Scheduled=latency(maximum=5000000), Service=latency(maximum=5000000),
                       SuccessfulScheduled=latency(maximum=5000000),
                       SuccessfulPerSecond=1, SuccessfulInWindow=2, CompletedInWindow=2, BelowLimits=True)
        self.reject(data)

    def test_Given_ThrottleFirst_When_SecondSlotDrains_Then_CannotClaimTimelySuccess(self):
        data = sample()
        current = data["stages"]["OVERLOAD"]["report"]["Streams"][1]
        current.update(Scheduled=latency(maximum=10000000), Service=latency(maximum=10000000),
                       SuccessfulScheduled=dict(Count=1, P50=10000000, P95=10000000, P99=10000000))
        self.reject(data)
        current.update(CompletedInWindow=1, SuccessfulInWindow=0, SuccessfulPerSecond=0)
        self.assertEqual("diagnostic", compare(data, sample("SqlServer"), REVISION)["scope"])
        current["Service"] = dict(Count=2, P50=0, P95=0, P99=0)
        self.reject(data)

    def test_Given_SwappedOrUnrelatedRun_When_Pairing_Then_Reject(self):
        for change in ({"format": True}, {"provider": "SqlServer"}, {"revision": "b" * 40}, {"raw": "private"}):
            self.reject(dict(sample(), **change))
        for field in ("MIXED", "REPLAY", "RECOVERY", "WITHDRAWAL"):
            data = sample()
            del data["stages"][field]
            self.reject(data)
        data = sample()
        for stage in data["stages"].values():
            if "resources" in stage:
                stage["resources"]["Runtime"] = "10.0.17"
        self.reject(data)

    def test_Given_UnknownFieldsOrWrongUnits_When_ReadingResources_Then_Reject(self):
        for section, change in (("Process", {"Gen0": True}), ("Process", {"raw": "private"}),
                                ("Storage", {"FileWriteBytes": 0}), ("Storage", {"BlockHits": -1}),
                                ("Storage", {"BlockReads": None})):
            data = sample()
            data["stages"]["MIXED"]["resources"][section].update(change)
            self.reject(data)

    def test_Given_ChangedScopeOrMissingSamples_When_Validating_Then_Reject(self):
        for change in (dict(Peak=1), dict(Drained=False), dict(Cancelled=True), dict(SecurityFailure=True),
                       dict(ReferenceSchedule=True), dict(MeetsNumericalTargets=True), dict(Limit=4)):
            data = sample()
            data["stages"]["MIXED"]["report"].update(change)
            self.reject(data)
        for change in (dict(Phase=1), dict(Stream=False), dict(Offered=1), dict(Missed=1), dict(Completed=1),
                       dict(Outcomes={"Success": 2.0}), dict(SuccessfulPerSecond=0.0), dict(CompletedInWindow=0),
                       dict(CompletedInWindow=1, SuccessfulInWindow=1, SuccessfulPerSecond=0.5),
                       dict(Service=latency(maximum=201)), dict(Scheduled=latency(1)), dict(SuccessfulScheduled=None)):
            data = sample()
            data["stages"]["MIXED"]["report"]["Streams"][0].update(change)
            self.reject(data)

    def test_Given_SubstitutedDenialOrUnverifiedAuthority_When_Validating_Then_Reject(self):
        for key, change in (("PERMISSION", {"permissionTicks": 50000001}), ("WITHDRAWAL", {"reads": 23}),
                            ("WITHDRAWAL", {"revokeTicks": 0}), ("REPLAY", {"codePublished": 1}),
                            ("REPLAY", {"refreshUnavailable": 2}), ("REPLAY", {"refreshReads": True})):
            data = sample()
            data["stages"][key].update(change)
            self.reject(data)
        data = sample()
        data["stages"]["OVERLOAD"]["report"]["Streams"][1]["Outcomes"] = {"Success": 1, "Denied": 1}
        self.reject(data)

    def test_Given_ProfiledExports_When_Comparing_Then_RequireMatchingExplicitScale(self):
        small = dict(Users=257, Applications=27, Policies=27, Tokens=54, Events=5346)
        population = dict(Users=100000, Applications=5000, Policies=5000, Tokens=10000, Events=990000)
        pg = dict(sample(), format=2, dataset=population)
        sql = dict(sample("SqlServer"), format=2, dataset=population)
        self.assertEqual(population, compare(pg, sql, REVISION)["dataset"])
        for second in (sample("SqlServer"), dict(sql, dataset=small), dict(sql, format=1),
                       dict(sample("SqlServer"), format=2), dict(sql, dataset=dict(population, Users=100000.0))):
            with self.assertRaises(ValueError):
                compare(pg, second, REVISION)
        self.assertNotIn("dataset", compare(sample(), sample("SqlServer"), REVISION))

    def test_Given_UntrustedFiles_When_BindingDigests_Then_RejectChangesWithoutEcho(self):
        with TemporaryDirectory() as root:
            args = [sys.executable, "-m", "scripts.capacity.compare", "--revision", REVISION]
            for key, engine in (("--postgres", "PostgreSql"), ("--sql-server", "SqlServer")):
                raw = json.dumps(sample(engine)).encode()
                path = Path(root, engine)
                path.write_bytes(raw)
                args.extend([key, str(path), key + "-sha256", sha256(raw).hexdigest()])
            for status in (0, 2):
                result = subprocess.run(args, text=True, capture_output=True, cwd=Path(__file__).resolve().parents[1], timeout=10)
                self.assertEqual(status, result.returncode)
                self.assertNotIn("private", result.stdout + result.stderr)
                path.write_text("private")


if __name__ == "__main__":
    run(9)
