"""Guard the production-mode HTTP evidence against false positives."""
from contextlib import nullcontext
import subprocess
import unittest
from unittest.mock import patch

from control_runner import run
from product_release import services

HEALTH = b"Content-Type: text/plain; charset=utf-8\r\nCache-Control: no-store\r\n"


def response(status=200, body=b"Healthy", headers=HEALTH):
    wire = (f"HTTP/1.1 {status} Test\r\nContent-Length: {len(body)}\r\n".encode() + headers + b"\r\n" + body)
    item = services.HTTPResponse(services.BufferedResponse(wire))
    item.begin()
    return item


class ServiceTests(unittest.TestCase):
    def test_Given_available_process_When_storage_unavailable_Then_exact_health_responses_are_required(self):
        services.expect(response(), 200, b"Healthy")
        services.expect(response(503, b"Unhealthy"), 503, b"Unhealthy")
        for invalid in (None, response(), response(503, b"Unhealthy", b""), response(503, b"Unhealthy", HEALTH * 2),
                        response(503, b"error details"), response(500, b"Unhealthy")):
            with self.assertRaises(ValueError):
                services.expect(invalid, 503, b"Unhealthy")

    def test_Given_dormant_route_When_redirect_cookie_challenge_or_content_appears_Then_reject(self):
        services.expect(response(404, b"", b""), 404, b"")
        for change in (response(302, b""), response(405, b""), response(404, b"unexpected"),
                       response(404, b"", b"Location: /\r\n"), response(404, b"", b"Set-Cookie: synthetic\r\n"),
                       response(404, b"", b"WWW-Authenticate: Test\r\n")):
            with self.assertRaises(ValueError):
                services.expect(change, 404, b"")

    def test_Given_startup_When_connection_refused_Then_only_initial_transport_is_retried(self):
        with patch.object(services.runtime, "command"), patch.object(services, "sleep"), patch.object(services, "generation", return_value="first"):
            with patch.object(services, "request", side_effect=[None, response()]):
                self.assertEqual("first", services.start("container", "api"))
            with patch.object(services, "request", side_effect=[response(500), response()]) as get:
                with self.assertRaises(ValueError):
                    services.start("container", "api")
                self.assertEqual(1, get.call_count)
            with patch.object(services, "monotonic", side_effect=[0, 61]), self.assertRaises(TimeoutError):
                services.start("container", "api")

    def test_Given_transport_problem_When_reading_Then_never_credit_failed_or_excessive_response(self):
        for code, data in ((1, b""), (42, b"partial"), (0, b"x" * 16385)):
            with patch("subprocess.run", return_value=subprocess.CompletedProcess([], code, data)), self.assertRaises(ValueError):
                services.request("container", "issuer", "/alive")

    def test_Given_process_replacement_When_probing_dormant_issuer_Then_abort_even_if_responses_match(self):
        with patch.object(services.production, "service", return_value=nullcontext("container")), \
                patch.object(services, "start", return_value="first"), patch.object(services, "generation", return_value="other"), \
                patch.object(services, "request"), patch.object(services, "expect"), self.assertRaises(ValueError):
            services.rehearse({})


if __name__ == "__main__":
    run(5)
