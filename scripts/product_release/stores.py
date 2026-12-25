"""Owned, loopback-only native databases for disposable release exercises."""
from contextlib import contextmanager
import json
import os
import re
import secrets
import subprocess
from tempfile import TemporaryDirectory
import time

from .contents import require
from .images import DOCKER
if __package__ == "product_release":
    import prepare_native_image as native
else:
    from .. import prepare_native_image as native

POSTGRES, SQL_SERVER = "PostgreSql", "SqlServer"
PORTS = {POSTGRES: 5432, SQL_SERVER: 1433}
PLATFORM, SESSIONS = "platform", "adminsessions"
STORES = (PLATFORM, SESSIONS)
SCHEMAS = {PLATFORM: "platform", SESSIONS: "bff"}


def docker(*args, values=None, sql=None, timeout=120):
    """Prevent inherited remote contexts, proxy injection and credentials in command arguments or errors."""
    with TemporaryDirectory() as config:
        env = {"PATH": os.environ["PATH"], "DOCKER_CONFIG": config, **(values or {})}
        result = subprocess.run([*DOCKER, *args], env=env, input=sql, text=True, capture_output=True,
                                timeout=timeout, check=False)
    if result.returncode:
        raise RuntimeError("Release database command failed")
    return result.stdout.strip()


def pinned(provider):
    """Use the AppHost's immutable reference and reject missing or mismatched local content."""
    ref = native.image_reference(provider, native.SETUPS[provider].read_text())
    try:
        docker("image", "inspect", ref, "--format={{.Id}}")
    except RuntimeError:
        docker("pull", ref, timeout=native.PULL_SECONDS[provider])
    digests = json.loads(docker("image", "inspect", ref, "--format={{json .RepoDigests}}"))
    expected = native.PROVIDERS[provider][1] + "@" + ref.split("@")[1]
    require(isinstance(digests, list) and (expected in digests or expected.removeprefix("docker.io/library/") in digests))
    return ref


def local_port(bindings, port):
    """Do not construct a connection string unless there is one explicit IPv4 loopback binding."""
    require(set(bindings) == {f"{port}/tcp"})
    binding, = bindings[f"{port}/tcp"]
    value = binding["HostPort"]
    require(binding["HostIp"] == "127.0.0.1" and re.fullmatch("[1-9][0-9]{0,4}", value) and int(value) <= 65535)
    return int(value)


class Database:
    """Use container-local SQL tools for independent observations, separate from the published application."""

    def __init__(self, provider, container, port, password, *, user=None):
        self.provider = provider
        self.container = container
        self.port = port
        self.password = password
        self.user = user or ("postgres" if provider == POSTGRES else "sa")

    def login(self, user, password):
        """Bind fresh commands to a separate fixed test principal, without any administrator fallback."""
        require(re.fullmatch("release_(issuer|api|worker|bff|bootstrap|registration)", user) and password and password != self.password)
        return Database(self.provider, self.container, self.port, password, user=user)

    def query(self, sql, database=None):
        """Only fixed exercise SQL enters stdin. Never include query input or output in an error."""
        if self.provider == POSTGRES:
            tool = ["psql", "-XAtq", "-v", "ON_ERROR_STOP=1", "-h", "127.0.0.1",
                    "-U", self.user, "-d", database or "postgres"]
            key = "PGPASSWORD"
        else:
            tool = ["/opt/mssql-tools18/bin/sqlcmd", "-S", "localhost", "-C", "-b", "-x", "-s", "|", "-h", "-1",
                    "-W", "-U", self.user, "-d", database or "master"]
            sql = "SET NOCOUNT ON; SET QUOTED_IDENTIFIER ON;\n" + sql
            key = "SQLCMDPASSWORD"
        result = docker("exec", "-i", "--env", key, self.container, *tool,
                        values={key: self.password}, sql=sql + "\n", timeout=30)
        return result.splitlines()

    def connection(self, database):
        """Target only a generated local installation, without using any caller-supplied connection settings."""
        require(database in STORES)
        if self.provider == POSTGRES:
            server = f"Host=127.0.0.1;Port={self.port};Username={self.user};SSL Mode=Disable"
        else:
            server = f"Server=127.0.0.1,{self.port};User Id={self.user};Encrypt=True;TrustServerCertificate=True"
        return f"{server};Database={database};Password={self.password};Pooling=False"

    def wait_ready(self):
        """Retry only a read-only readiness check while the engine initializes."""
        deadline = time.monotonic() + 120
        while time.monotonic() < deadline:
            try:
                if self.query("SELECT 1;") == ["1"]:
                    return
            except RuntimeError:
                pass
            time.sleep(1)
        raise TimeoutError("Release database readiness timed out")


@contextmanager
def isolated(provider):
    """Create one fresh engine. Remove the owned container and its anonymous volumes on every exit."""
    ref = pinned(provider)
    port = PORTS[provider]
    password = "Db7!" + secrets.token_hex(24)
    values = ({"POSTGRES_PASSWORD": password, "POSTGRES_INITDB_ARGS": "--auth-host=scram-sha-256"} if provider == POSTGRES else
              {"MSSQL_SA_PASSWORD": password, "ACCEPT_EULA": "Y", "MSSQL_PID": "Developer"})
    container = docker("create", "--pull=never", "--log-driver=none", "--ulimit=core=0:0",
                       "--publish", f"127.0.0.1::{port}", *["--env=" + key for key in values], ref, values=values)
    require(re.fullmatch("[0-9a-f]{64}", container))
    try:
        docker("start", container)
        bindings = json.loads(docker("inspect", "--format={{json .NetworkSettings.Ports}}", container))
        database = Database(provider, container, local_port(bindings, port), password)
        database.wait_ready()
        yield database
    finally:
        docker("rm", "-fv", container)
