"""Native PostgreSQL custom archives confined to a private directory in the owned database container."""
from contextlib import contextmanager
import re

from .contents import require
from .recovery import TARGETS
from .stores import POSTGRES, STORES, docker

ROLES = {"release_" + role for role in ("issuer", "api", "bff", "worker", "bootstrap", "registration")}


def execute(owner, *command):
    """Only the native clients receive a password. Keep binary output inside the container."""
    client = command[0] in ("pg_dump", "pg_restore")
    options = ("--env", "PGPASSWORD") if client else ()
    return docker("exec", "--user", "postgres", *options, owner.container,
                  "sh", "-c", 'umask 077; exec "$@"', "release", *command,
                  values={"PGPASSWORD": owner.password} if client else None)


def isolate(owner, name):
    require(name in TARGETS.values() and name not in STORES)
    owner.query(f"CREATE DATABASE {name} TEMPLATE template0 ALLOW_CONNECTIONS false CONNECTION LIMIT 0;")
    owner.query(f"REVOKE ALL ON DATABASE {name} FROM PUBLIC;")
    owner.query(f"ALTER DATABASE {name} ALLOW_CONNECTIONS true;")
    verify_isolation(owner, name)


def verify_isolation(owner, name):
    require(owner.query("SELECT current_database(), current_user;", name) == [f"{name}|postgres"])
    roles = owner.query(f"SELECT rolname, has_database_privilege(rolname,'{name}','CONNECT')::int "
                        "FROM pg_roles WHERE rolcanlogin AND rolname <> 'postgres' ORDER BY rolname;")
    require(sorted(roles) == sorted(f"{role}|0" for role in ROLES))


def restore_pair(owner, directory):
    for store, target in TARGETS.items():
        isolate(owner, target)
        execute(owner, "pg_restore", "--exit-on-error", "--single-transaction", "--no-owner", "--no-acl",
                "-h", "127.0.0.1", "-U", "postgres", "-w", "-d", target, f"{directory}/{store}.dump")
        verify_isolation(owner, target)


@contextmanager
def archives(owner):
    require(owner.provider == POSTGRES and owner.user == "postgres")
    directory = execute(owner, "mktemp", "-d", "/tmp/release-XXXXXXXXXX")
    require(re.fullmatch(r"/tmp/release-[A-Za-z0-9]{10}", directory))
    try:
        require(execute(owner, "stat", "-c", "%a", directory) == "700")
        for store in STORES:
            path = f"{directory}/{store}.dump"
            execute(owner, "pg_dump", "-Fc", "-h", "127.0.0.1", "-U", "postgres", "-w", "-d", store, "-f", path)
            require(execute(owner, "stat", "-c", "%a", path) == "600")
            execute(owner, "test", "-s", path)
        yield lambda: restore_pair(owner, directory)
        for target in TARGETS.values():
            verify_isolation(owner, target)
    finally:
        execute(owner, "rm", "-f", *(f"{directory}/{store}.dump" for store in STORES))
        execute(owner, "rmdir", directory)
