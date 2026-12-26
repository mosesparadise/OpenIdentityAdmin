"""Compare native migration histories with the reviewed source commit and packaged EF runtime."""
from pathlib import Path
import re
import secrets
import subprocess

from .contents import HOSTS, read, require
from .stores import PLATFORM, PORTS, SESSIONS, STORES

ROOT = Path(__file__).resolve().parents[2]
FOLDERS = {
    PLATFORM: ("Platform", "PlatformDbContextModelSnapshot.cs"),
    SESSIONS: ("Sessions", "AdminSessionDbContextModelSnapshot.cs"),
}
HISTORY = {PLATFORM: 'platform."PlatformMigrations"', SESSIONS: 'bff."SessionMigrations"'}
VERSION_KEY = "Microsoft.EntityFrameworkCore/"
INVENTORY = ("SELECT TABLE_SCHEMA, TABLE_NAME FROM INFORMATION_SCHEMA.TABLES "
             "WHERE TABLE_TYPE='BASE TABLE' AND TABLE_SCHEMA NOT IN ('pg_catalog','information_schema') "
             "ORDER BY TABLE_SCHEMA, TABLE_NAME;")


def catalog(revision, provider, store):
    """Derive IDs from paired migration files without loading the assembly or consulting the working tree."""
    require(re.fullmatch("[0-9a-f]{40}", revision) and provider in PORTS)
    folder, snapshot = FOLDERS[store]
    tree = f"{revision}:src/migrations/IdentityPlatform.Migrations.{provider}/{folder}"
    names = subprocess.check_output(["git", "--no-replace-objects", "ls-tree", "--name-only", tree],
                                    cwd=ROOT, text=True, timeout=30).splitlines()
    ids = sorted(name[:-3] for name in names if re.fullmatch(r"[0-9]{14}_[A-Za-z0-9_]+\.cs", name))
    pairs = [key + suffix for key in ids for suffix in (".cs", ".Designer.cs")]
    require(ids and sorted(names) == sorted([snapshot, *pairs]))
    return ids


def expected(root, revision, provider):
    """Fresh installation applies every step using the published Migrator's EF version."""
    deps = read(root / "migrator" / (HOSTS["migrator"] + ".deps.json"))
    version, = [key.removeprefix(VERSION_KEY) for key in deps["libraries"] if key.startswith(VERSION_KEY)]
    require(re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", version))
    return {store: [f"{key}|{version}" for key in catalog(revision, provider, store)] for store in STORES}


def verify(database, histories):
    """Compare full lists, preserving duplicates, provider-specific IDs, order and product versions."""
    for store in STORES:
        query = f'SELECT "MigrationId", "ProductVersion" FROM {HISTORY[store]} ORDER BY "MigrationId";'
        require(database.query(query, store) == histories[store])


def mark(database):
    """Place one non-product continuity marker in each database before repeating the command."""
    before = {}
    for store in STORES:
        marker = secrets.token_hex(16)
        database.query("CREATE TABLE ReleaseWitness (MarkerValue varchar(32) NOT NULL);", store)
        database.query("CREATE TABLE ReleaseInvalidation (TicketDigest varchar(64) PRIMARY KEY, RevokedAt bigint NOT NULL);", store)
        database.query(f"INSERT INTO ReleaseWitness (MarkerValue) VALUES ('{marker}');", store)
        tables = database.query(INVENTORY, store)
        require(tables and database.query("SELECT MarkerValue FROM ReleaseWitness;", store) == [marker])
        before[store] = (marker, tables)
    return before


def verify_continuity(database, before):
    for store in STORES:
        marker, tables = before[store]
        require(database.query(INVENTORY, store) == tables)
        require(database.query("SELECT MarkerValue FROM ReleaseWitness;", store) == [marker])
