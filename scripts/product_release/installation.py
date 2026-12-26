"""Install the verified release in two empty, private databases per provider."""
import argparse
import os
from pathlib import Path
import subprocess

from . import bootstrap, bootstrap_state, histories, manifest, postgres_restore, privileges, recovery
from . import replacement, rollover, sqlserver_restore
from .contents import HOSTS, require
from .stores import PLATFORM, PORTS, POSTGRES, SCHEMAS, SESSIONS, SQL_SERVER, STORES, isolated

EMPTY_TABLES = {
    PLATFORM: ("AspNetUsers", "AdministratorBootstrapReceipt", "OpenIddictApplications", "SecurityAuditIntent"),
    SESSIONS: ("AdminSessionTicket", "BrowserSessionAudit", "AuditDispatch"),
}


def upgrade(root, database):
    """Run the published command once, with its own production settings and no inherited activation flags."""
    env = {"PATH": os.environ["PATH"], "DOTNET_ENVIRONMENT": "Production", "DOTNET_EnableDiagnostics": "0",
           "Database__Provider": database.provider, "Operation": "upgrade",
           "LocalDevelopment__ProvisionRuntimeRoles": "false"}
    env.update({"ConnectionStrings__" + name: database.connection(name) for name in STORES})
    result = subprocess.run(["dotnet", HOSTS["migrator"] + ".dll"], cwd=root / "migrator", env=env,
                            capture_output=True, check=False, timeout=210)
    if result.returncode:
        raise RuntimeError("Published database upgrade failed")


def create_empty(database):
    for store in STORES:
        database.query(f"CREATE DATABASE {store};")
        rows = database.query("SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE='BASE TABLE' "
                              "AND TABLE_SCHEMA NOT IN ('pg_catalog','information_schema');", store)
        require(rows == ["0"])


def check_install(database):
    """Independently prove installation in both stores and absence of bootstrap or session state."""
    for store, schema in SCHEMAS.items():
        other = SCHEMAS[SESSIONS if store == PLATFORM else PLATFORM]
        rows = database.query(f"SELECT COUNT(*) FROM INFORMATION_SCHEMA.SCHEMATA WHERE SCHEMA_NAME='{other}';", store)
        require(rows == ["0"])
        rows = database.query(f'SELECT COUNT(*) FROM {histories.HISTORY[store]};', store)
        require(len(rows) == 1 and rows[0].isascii() and rows[0].isdecimal() and int(rows[0]) > 0)
        for table in EMPTY_TABLES[store]:
            require(database.query(f'SELECT COUNT(*) FROM {schema}."{table}";', store) == ["0"])


def recovery_drill(root, revision, digest, database, issuer, expected, before, initialized):
    archives = {POSTGRES: postgres_restore.archives, SQL_SERVER: sqlserver_restore.archives}
    with rollover.prepared(root, issuer) as capture:
        histories.verify_continuity(database, before)
        require(bootstrap_state.fingerprints(database) == initialized)
        bootstrap_state.inert(database)

        def dependencies():
            restore = capture()

            def cold_start():
                manifest.verify(root, revision, digest)
                restore()

            return cold_start

        return recovery.check(database, expected, before, initialized, archives[database.provider], dependencies)


def rehearse(root, revision, digest):
    manifest.verify(root, revision, digest)
    for provider in PORTS:
        expected = histories.expected(root, revision, provider)
        with isolated(provider) as database:
            create_empty(database)
            upgrade(root, database)
            check_install(database)
            histories.verify(database, expected)
            before = histories.mark(database)
            upgrade(root, database)
            histories.verify(database, expected)
            logins = privileges.check(database, expected)
            check_install(database)
            bootstrap.check(root, database)
            initialized = bootstrap_state.fingerprints(database)
            replacement.check(root, database, logins, expected)
            result = recovery_drill(root, revision, digest, database, logins["issuer"], expected, before, initialized)
        print(f"{result} revision={revision} digest={digest}", flush=True)
        print(f"{provider} installation, repeat, permissions, bootstrap, replacement and issuer protection verified.", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--revision", required=True)
    parser.add_argument("--digest", required=True)
    args = parser.parse_args()
    rehearse(args.directory, args.revision, args.digest)
