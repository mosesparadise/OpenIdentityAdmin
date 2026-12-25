"""Roll two generations of each published web service and interrupt disposable storage access."""
from contextlib import ExitStack, contextmanager
from http.client import HTTPConnection
import os
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
from time import monotonic, sleep

from . import histories, privileges, production, services
from .contents import HOSTS, require
from .stores import POSTGRES, STORES

LOOPBACK = "127.0.0.1"


def settings(role, login, home):
    """Keep SQL credentials out of argv and permit only one role's non-pooled store."""
    require(role in production.SERVICES and login.user == "release_" + role)
    store = privileges.STORE[role]
    return {"PATH": os.environ["PATH"], "HOME": home, "TMPDIR": home, "DOTNET_EnableDiagnostics": "0",
            "DOTNET_ENVIRONMENT": "Production", "ASPNETCORE_ENVIRONMENT": "Production",
            "ASPNETCORE_URLS": f"http://{LOOPBACK}:0", "AllowedHosts": f"{role}.release.invalid",
            "Database__Provider": login.provider, "ConnectionStrings__" + store: login.connection(store)}


def listener(pid):
    """Find only the owned Linux process's ephemeral Kestrel listener, without parsing application logs."""
    root = Path("/proc") / str(pid)
    sockets = set()
    for link in (root / "fd").iterdir():
        try:
            sockets.add(os.readlink(link))
        except FileNotFoundError:
            continue
    ports = []
    for row in (root / "net/tcp").read_text().splitlines()[1:]:
        fields = row.split()
        if fields[3] == "0A" and "socket:[" + fields[9] + "]" in sockets:
            address, port = fields[1].split(":")
            require(address == "0100007F")
            ports.append(int(port, 16))
    require(len(ports) <= 1)
    return ports[0] if ports else None


class Service:
    def __init__(self, process, role):
        self.process = process
        self.role = role
        self.deadline = monotonic() + services.START_SECONDS
        while monotonic() < self.deadline:
            require(process.poll() is None)
            self.port = listener(process.pid)
            if self.port:
                return
            sleep(0.1)
        raise TimeoutError("No service listener")

    def probe(self, path, status, body, *, starting=False):
        """Recheck the same live PID and port. A dead listener can never stand in for negative readiness."""
        require(self.process.poll() is None and listener(self.process.pid) == self.port)
        connection = HTTPConnection(LOOPBACK, self.port, timeout=12)
        try:
            connection.request("GET", path, headers={"Host": f"{self.role}.release.invalid", "Connection": "close"})
            with connection.getresponse() as response:
                pending = starting and path == "/health" and response.status == 503
                if pending:
                    services.expect(response, 503, b"Unhealthy")
                else:
                    services.expect(response, status, body)
        finally:
            connection.close()
        require(self.process.poll() is None)
        return not pending

    def admit(self):
        """Allow a live process to report not ready only before admission, under its original startup deadline."""
        while monotonic() < self.deadline:
            self.probe("/alive", 200, b"Healthy")
            ready = self.probe("/health", 200, b"Healthy", starting=True)
            if ready and monotonic() < self.deadline:
                return
            sleep(0.25)
        raise TimeoutError("Service readiness deadline exceeded")

    def check(self, ready):
        self.probe("/alive", 200, b"Healthy")
        self.probe("/health", 200 if ready else 503, b"Healthy" if ready else b"Unhealthy")
        self.probe("/alive", 200, b"Healthy")


@contextmanager
def running(root, role, login, *, protection=None):
    """Start the verified entry point directly. Require graceful retirement and bound emergency cleanup."""
    with TemporaryDirectory() as home:
        config = settings(role, login, home)
        if protection is not None:
            require(role == "issuer" and all(name in ("Identity__Issuer", "Identity__KeyInventory__Directory")
                                           or name.startswith("Identity__Protection__") for name in protection))
            config.update(protection)
        process = subprocess.Popen(["dotnet", HOSTS[role] + ".dll"], cwd=root / role,
                                   env=config, umask=0o077, stdin=subprocess.DEVNULL,
                                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        try:
            service = Service(process, role)
            service.admit()
            yield service
            require(process.poll() is None)
        finally:
            if process.poll() is None:
                process.terminate()
                try:
                    status = process.wait(timeout=35)
                except subprocess.TimeoutExpired:
                    process.kill()
                    process.wait(timeout=10)
                    raise
                require(status == 0)


@contextmanager
def interrupted(owner, store):
    """Interrupt only a fixed disposable database. Check engine state and restore it even on probe failure."""
    require(store in STORES)
    if owner.provider == POSTGRES:
        disable = f"ALTER DATABASE {store} ALLOW_CONNECTIONS false;"
        observe = f"SELECT datallowconn::int FROM pg_database WHERE datname='{store}';"
        enable = f"ALTER DATABASE {store} ALLOW_CONNECTIONS true;"
    else:
        disable = f"ALTER DATABASE {store} SET OFFLINE WITH ROLLBACK IMMEDIATE;"
        observe = f"SELECT COUNT(*) FROM sys.databases WHERE name='{store}' AND state_desc='OFFLINE';"
        enable = f"ALTER DATABASE {store} SET ONLINE;"
    try:
        owner.query(disable)
        require(owner.query(observe) == (["0"] if owner.provider == POSTGRES else ["1"]))
        yield
    finally:
        owner.query(enable)
        require(owner.query("SELECT 1;", store) == ["1"])


def roll(stack, root, role, login):
    with running(root, role, login) as old:
        replacement = stack.enter_context(running(root, role, login))
        require(old.process.pid != replacement.process.pid and old.port != replacement.port)
        old.check(True)
        replacement.check(True)
    replacement.check(True)
    return replacement


def check(root, owner, logins, expected):
    with ExitStack() as fleet:
        replacements = [roll(fleet, root, role, logins[role]) for role in production.SERVICES]
        with ExitStack() as outage:
            for store in STORES:
                outage.enter_context(interrupted(owner, store))
            for service in replacements:
                service.check(False)
        for service in replacements:
            service.check(True)
    histories.verify(owner, expected)
