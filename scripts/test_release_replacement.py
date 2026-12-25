"""Require positive overlap, negative readiness and recovery with bounded cleanup."""
from contextlib import ExitStack, contextmanager
from pathlib import Path
import subprocess
import unittest
from unittest.mock import Mock, call, patch

from control_runner import run
from product_release import replacement, stores


class ReplacementTests(unittest.TestCase):
    def test_Given_Bff_When_Configuring_Then_FailClosedOnWrongIdentityAndIsolateSessionConnection(self):
        login = stores.Database("PostgreSql", "owned", 44001, "disposable", user="release_bff")
        env = replacement.settings("bff", login, "scratch")
        self.assertEqual("http://127.0.0.1:0", env["ASPNETCORE_URLS"])
        self.assertEqual("Production", env["DOTNET_ENVIRONMENT"])
        self.assertIn("release_bff", env["ConnectionStrings__adminsessions"])
        self.assertNotIn("ConnectionStrings__platform", env)
        with self.assertRaises(ValueError):
            replacement.settings("issuer", login, "scratch")
        with self.assertRaises(ValueError):
            replacement.settings("api", stores.Database("SqlServer", "owner", 1433, "disposable"), "scratch")

    def test_Given_HealthyOverlap_When_Rolling_Then_CheckReplacementBeforeAndAfterRetirement(self):
        events = []
        @contextmanager
        def running(*args):
            number = len(events)
            service = Mock(port=5000 + number)
            service.process.pid = 1000 + number
            service.check.side_effect = lambda healthy: events.append(("ready", number, healthy))
            events.append(("start", number))
            try:
                yield service
            finally:
                events.append(("end", number))
        with patch.object(replacement, "running", running), ExitStack() as stack:
            replacement.roll(stack, Path("release"), "issuer", Mock())
        self.assertEqual([("start", 0), ("start", 1), ("ready", 0, True), ("ready", 1, True),
                          ("end", 0), ("ready", 1, True), ("end", 1)], events)

    def test_Given_DeadProcessOrReboundPort_When_Probing_Then_RejectBeforeHttp(self):
        for status, port in ((0, 4000), (None, 4001)):
            process = Mock()
            process.poll.side_effect = [None, status]
            with patch.object(replacement, "listener", side_effect=[4000, port]), \
                    patch.object(replacement, "HTTPConnection") as http, self.assertRaises(ValueError):
                replacement.Service(process, "api").check(False)
            http.assert_not_called()

    def test_Given_Interruption_When_ProbeFails_Then_RestoreDatabaseAndVerifyConnectivity(self):
        for provider, offline, enable in (("PostgreSql", "0", "ALLOW_CONNECTIONS true"), ("SqlServer", "1", "SET ONLINE")):
            owner = Mock(provider=provider)
            owner.query.side_effect = [[], [offline], [], ["1"]]
            with self.assertRaises(TimeoutError), replacement.interrupted(owner, "platform"):
                raise TimeoutError
            self.assertIn(enable, owner.query.call_args_list[-2].args[0])
            self.assertEqual(call("SELECT 1;", "platform"), owner.query.call_args)

    def test_Given_StoreStillOnlineOrRecoveryMissing_When_Interrupting_Then_Fail(self):
        for offline, recovered in ((["1"], ["1"]), (["0"], [])):
            owner = Mock(provider="PostgreSql")
            owner.query.side_effect = [[], offline, [], recovered]
            with self.assertRaises(ValueError), replacement.interrupted(owner, "adminsessions"):
                pass
            self.assertEqual(4, owner.query.call_count)

    def test_Given_StorageInterruption_When_Probing_Then_RequireLiveBeforeAndAfterExactUnhealthy(self):
        service = Mock()
        replacement.Service.check(service, False)
        self.assertEqual([call("/alive", 200, b"Healthy"), call("/health", 503, b"Unhealthy"),
                          call("/alive", 200, b"Healthy")], service.probe.call_args_list)

    def test_Given_StartupPending_When_Admitting_Then_RequireSuccessfulReadinessWithinOriginalBudget(self):
        service = Mock(deadline=60)
        service.probe.side_effect = [True, False, True, True]
        with patch.object(replacement, "monotonic", side_effect=[1, 6, 7]), patch.object(replacement, "sleep"):
            replacement.Service.admit(service)
        self.assertEqual([call("/alive", 200, b"Healthy"), call("/health", 200, b"Healthy", starting=True)] * 2,
                         service.probe.call_args_list)
        service.probe.side_effect = [True, True]
        with patch.object(replacement, "monotonic", side_effect=[59, 61, 62]), patch.object(replacement, "sleep"), \
                self.assertRaises(TimeoutError):
            replacement.Service.admit(service)

    def test_Given_PendingResponse_When_Starting_Then_RejectUnexpectedStatusOrInvalidBody(self):
        process = Mock()
        process.poll.return_value = None
        with patch.object(replacement, "listener", return_value=5010), patch.object(replacement, "HTTPConnection") as http:
            response = http.return_value.getresponse.return_value.__enter__.return_value
            service = replacement.Service(process, "api")
            for status, body in ((500, b"Unhealthy"), (503, b"wrong")):
                response.status = status
                response.read.return_value = body
                response.headers.get_all.side_effect = lambda name: ["no-store"] if name == "Cache-Control" else []
                response.headers.get_content_type.return_value = "text/plain"
                with self.assertRaises(ValueError):
                    service.probe("/health", 200, b"Healthy", starting=True)
            response.read.return_value = b"Unhealthy"
            self.assertFalse(service.probe("/health", 200, b"Healthy", starting=True))
            with self.assertRaises(ValueError):
                service.probe("/health", 200, b"Healthy")

    def test_Given_StalledRetirement_When_Stopping_Then_KillAndFail(self):
        process = Mock()
        process.poll.return_value = None
        process.wait.side_effect = [subprocess.TimeoutExpired("dotnet", 35), -9]
        with patch.object(subprocess, "Popen", return_value=process), patch.object(replacement, "Service"), \
                patch.object(replacement, "settings"), self.assertRaises(subprocess.TimeoutExpired):
            with replacement.running(Path("release"), "issuer", Mock()):
                pass
        process.terminate.assert_called_once()
        process.kill.assert_called_once()


if __name__ == "__main__":
    run(9)
