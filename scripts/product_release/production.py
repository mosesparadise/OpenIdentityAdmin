"""Check the exact environment and real activation failures of isolated production-mode hosts."""
import argparse
from contextlib import contextmanager
from pathlib import Path
import subprocess

from . import images, inspect_images, runtime
from .contents import HOSTS, read, require
from .inspect_images import PIN

CONNECTIONS = {
    "PostgreSql": "Host=127.0.0.1;Port=1;Database=probe;Username=probe;Timeout=1",
    "SqlServer": "Server=127.0.0.1,1;Database=probe;User ID=probe;Encrypt=True;Connect Timeout=1",
}
SERVICES = ("issuer", "api", "bff", "worker")
DEMO_HOSTS = ("issuer", "api", "bff")
DEMO = "LocalDemo__Enabled=true"
PILOT = "Pilot__Enabled=true"
DENIALS = {
    DEMO: b"Invalid local demo configuration. Use the explicit disposable Development profile.",
    PILOT: b"Invalid first-party pilot configuration. Only an explicitly configured Development pilot is supported.",
}


def environment(role, provider):
    """Use a loopback listener, fixed host binding and a single unreachable synthetic store."""
    require(role in SERVICES and provider in CONNECTIONS)
    store = "adminsessions" if role == "bff" else "platform"
    return ["DOTNET_ENVIRONMENT=Production", "ASPNETCORE_ENVIRONMENT=Production",
            "ASPNETCORE_URLS=http://127.0.0.1:8080", f"AllowedHosts={role}.release.invalid",
            "Database__Provider=" + provider, f"ConnectionStrings__{store}=" + CONNECTIONS[provider]]


def check_startup(config, role, provider, *, rejection=None):
    """Reject additions including alternate spellings, environment aliases, proxies and injected commands."""
    expected = [*PIN["environment"], "HOME=/tmp", "TMPDIR=/tmp", "DOTNET_EnableDiagnostics=0",
                *environment(role, provider)]
    if rejection is not None:
        require(rejection in DENIALS and role in DEMO_HOSTS and (rejection == DEMO or role == "issuer"))
        expected.append(rejection)
    require(sorted(config["Env"]) == sorted(expected))
    require(config["Entrypoint"] == ["dotnet", HOSTS[role] + ".dll"] and not config.get("Cmd"))
    require(config["WorkingDir"] == "/app" and not config.get("Healthcheck"))


@contextmanager
def service(receipt, role, provider):
    """Only yield an inspected container configured for the unmodified service entry point."""
    with runtime.isolated(receipt["images"][role], environment=environment(role, provider)) as (container, info):
        check_startup(info["Config"], role, provider)
        yield container


def reject_activation(receipt, role, provider, switch):
    """Use a dedicated failing path. A database configuration failure also exits 2, so verify the reason."""
    require(switch in DENIALS and role in DEMO_HOSTS)
    settings = [*environment(role, provider), switch]
    with runtime.isolated(receipt["images"][role], environment=settings) as (container, info):
        check_startup(info["Config"], role, provider, rejection=switch)
        process = subprocess.run([*images.DOCKER, "start", "--attach", container],
                                 capture_output=True, timeout=60, check=False)
        require(process.returncode == 2 and process.stderr.strip() == DENIALS[switch] and not process.stdout.strip())


def rehearse(receipt):
    for provider in CONNECTIONS:
        for role in DEMO_HOSTS:
            reject_activation(receipt, role, provider, DEMO)
        reject_activation(receipt, "issuer", provider, PILOT)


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
    print("All eight production activation denials verified.")
