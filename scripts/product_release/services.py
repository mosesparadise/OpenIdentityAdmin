"""Exercise packaged entry points on private loopback with unavailable synthetic storage."""
import argparse
import json
from http.client import HTTPResponse
from io import BytesIO
from pathlib import Path
import subprocess
from time import monotonic, sleep

from . import images, inspect_images, production, runtime
from .contents import read, require

ROUTES = {
    "issuer": ("/.well-known/openid-configuration", "/connect/authorize", "/connect/jwks", "/connect/token", "/account/administrator/login",
               "/account/login", "/assets/login.js"),
    "api": ("/openapi/v1.json", "/api/v1/applications", "/api/v1/users"),
    "bff": ("/", "/applications", "/bff/session", "/bff/login", "/bff/api/v1/applications",
            "/bff/api/v1/applications/antiforgery", "/admin-assets/app.js", "/openapi/v1.json", "/openapi/bff-v1.json", "/docs/scalar/", "/docs/swagger/index.html"),
    "worker": ("/metrics", "/openapi/v1.json", "/api/v1/applications"),
}
# A fixed, bounded transport inside the network namespace. No shell interpolation of HTTP data.
TRANSPORT = 'exec 3<>/dev/tcp/127.0.0.1/8080 || exit 42; cat >&3; head -c 16385 <&3'
START_SECONDS = 60


class BufferedResponse:
    """HTTPResponse needs only a binary makefile to parse an already received response."""

    def __init__(self, data):
        self.data = data

    def makefile(self, mode):
        require(mode == "rb")
        return BytesIO(self.data)


def request(container, role, path):
    """Return None only when the listener is not yet accepting connections."""
    method = "POST" if path == "/connect/token" else "GET"
    wire = f"{method} {path} HTTP/1.1\r\nHost: {role}.release.invalid\r\nContent-Length: 0\r\nConnection: close\r\n\r\n".encode("ascii")
    result = subprocess.run([*images.DOCKER, "exec", "-i", container, "timeout", "12", "/bin/bash", "-c", TRANSPORT],
                            input=wire, capture_output=True, timeout=20, check=False)
    if result.returncode == 42 and not result.stdout:
        return None
    require(result.returncode == 0 and len(result.stdout) <= 16384)
    response = HTTPResponse(BufferedResponse(result.stdout))
    response.begin()
    return response


def expect(response, status, body):
    """Check exact HTTP outcomes without printing headers, bodies or service output."""
    require(response is not None and response.status == status)
    require(not any(response.headers.get_all(name) for name in ("Location", "Set-Cookie", "WWW-Authenticate")))
    if status in (200, 503):
        require(response.headers.get_all("Cache-Control") == ["no-store"])
        require(response.headers.get_content_type() == "text/plain")
    require(response.read() == body)


def generation(container):
    """Require the original process to remain alive across all checks."""
    info, = json.loads(runtime.command("container", "inspect", container, stdout=subprocess.PIPE).stdout)
    require(info["State"]["Running"] and info["RestartCount"] == 0)
    return info["State"]["StartedAt"]


def start(container, role):
    runtime.command("start", container, stdout=subprocess.DEVNULL)
    end = monotonic() + START_SECONDS
    while monotonic() < end:
        response = request(container, role, "/alive")
        if response is not None:
            expect(response, 200, b"Healthy")
            return generation(container)
        sleep(0.25)
    raise TimeoutError("Candidate liveness deadline exceeded")


def rehearse(receipt):
    for provider in production.CONNECTIONS:
        for role in production.SERVICES:
            with production.service(receipt, role, provider) as container:
                started = start(container, role)
                expect(request(container, role, "/health"), 503, b"Unhealthy")
                for path in ROUTES[role]:
                    expect(request(container, role, path), 404, b"")
                expect(request(container, role, "/alive"), 200, b"Healthy")
                require(generation(container) == started)
            print(f"Checked isolated {role} ({provider})", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("receipt", type=Path)
    parser.add_argument("--revision", required=True)
    parser.add_argument("--digest", required=True)
    args = parser.parse_args()
    candidate = read(args.receipt)
    inspect_images.verify(args.directory, args.revision, args.digest, candidate)
    rehearse(candidate)
