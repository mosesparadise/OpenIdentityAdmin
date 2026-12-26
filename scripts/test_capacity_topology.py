"""Distinguish a matching declaration from shared-worker measurements and invalid data."""
from itertools import combinations
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from capacity import topology
from control_runner import run


def example():
    nodes = {}
    for key, cores, gib in (("app1", 2, 4), ("app2", 2, 4), ("database", 4, 16), ("driver", 2, 2)):
        nodes[key] = {"placement": len(nodes) + 1, "millicpu": cores * 1000, "memory_bytes": gib * 1073741824}
    return {"format": 1, "revision": "a" * 40, "digest": "b" * 64, "provider": "PostgreSql",
            "engine": "18.1", "runtime": "10.0.16", "build": "Release", "layout": "dedicated", "nodes": nodes}


def classify(value):
    return topology.classify(value, "a" * 40, "b" * 64)


class TopologyTests(unittest.TestCase):
    def test_Given_ExpectedPlacements_When_Checking_Then_MatchOnlyDeclaredInputs(self):
        for provider, engine in (("PostgreSql", "18.1"), ("SqlServer", "16.0.4215.2")):
            self.assertEqual("declared-match", classify(dict(example(), provider=provider, engine=engine)))
        self.assertEqual("diagnostic", classify(dict(example(), layout="shared")))

    def test_Given_AnyOverlapOrDrift_When_Checking_Then_Diagnostic(self):
        for left, right in combinations(example()["nodes"], 2):
            value = example()
            value["nodes"][left]["placement"] = value["nodes"][right]["placement"]
            self.assertEqual("diagnostic", classify(value))
        for role in ("app1", "app2", "database"):
            for field in ("millicpu", "memory_bytes"):
                for delta in (-1, 1):
                    value = example()
                    value["nodes"][role][field] += delta
                    self.assertEqual("diagnostic", classify(value))

    def test_Given_WrongBuildOrIdentity_When_Checking_Then_Reject(self):
        for change in (dict(format=True), dict(build="Debug"), dict(provider="other"), dict(engine="16.0.4215.2"),
                       dict(provider="SqlServer"), dict(engine="18"), dict(runtime="10.0.16-preview"),
                       dict(revision="c" * 40), dict(digest="c" * 64), dict(nodes={}), dict(extra="private")):
            with self.assertRaises(ValueError):
                classify({**example(), **change})

    def test_Given_MalformedPlacement_When_Checking_Then_RejectWithoutEcho(self):
        for replacement in (True, None, 4.0, "private", 0, -1):
            value = example()
            value["nodes"]["driver"]["placement"] = replacement
            with self.assertRaisesRegex(ValueError, "^Invalid capacity declaration$"):
                classify(value)

    def test_Given_OversizedOrAmbiguousInput_When_Reading_Then_Reject(self):
        with TemporaryDirectory() as root:
            path = Path(root) / "example"
            for data in (b'{"nodes":{"app1":1,"app1":2}}', b'{}' + b' ' * 4095, b'\xff', b''):
                path.write_bytes(data)
                with self.assertRaises(ValueError):
                    topology.load(path)

    def test_Given_InconsistentCandidate_When_Verifying_Then_StopBeforeReadingConfiguration(self):
        with patch.object(topology.manifest, "verify", side_effect=ValueError), \
                patch.object(topology.preflight, "reviewed_sources") as read, self.assertRaises(ValueError):
            topology.verify(example(), Path("release"), "a" * 40, "b" * 64)
        read.assert_not_called()

    def test_Given_LocalQuota_When_Observing_Then_NeverInferIsolationOrRoundUp(self):
        with TemporaryDirectory() as root:
            directory = Path(root)
            self.assertIsNone(topology.worker(directory)["memory_max_bytes"])
            for cpu, expected in (("max 100000", None), ("100000 0", None), ("399999 100000", 3999),
                                  ("800000 100000", 8000), ("-1 1", None), ("1", None)):
                (directory / "cpu.max").write_text(cpu)
                (directory / "memory.max").write_text("max")
                result = topology.worker(directory)
                self.assertEqual("diagnostic", result["layout"])
                self.assertEqual(expected, result["quota_millicpu"])
                self.assertIsNone(result["memory_max_bytes"])


if __name__ == "__main__":
    run(7)
