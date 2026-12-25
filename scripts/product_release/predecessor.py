"""Apply a committed earlier Migrator and prove forward-only, data-preserving release upgrades."""
import argparse
from contextlib import contextmanager
from pathlib import Path
from tempfile import TemporaryDirectory

from . import histories, installation, manifest, publish
from .contents import require
from .stores import PLATFORM, PORTS, SESSIONS, STORES, isolated

PRIOR = "dddc8abbbd481b775a443b63cfb799e89c5be328"
INPUTS = ("src", ".editorconfig", "Directory.Build.props", "Directory.Packages.props",
          "global.json", "NuGet.Config", "eng/contracts/vendor/swagger-wrapper/feed")
ADDED = {PLATFORM: {"platform|AuditDispatch", "platform|ConfigurationIssue", "platform|ConfigurationJob"},
         SESSIONS: {"bff|AuditDispatch"}}


@contextmanager
def producer():
    """Build the pinned prior installer in a private snapshot, outside all candidate directories."""
    with TemporaryDirectory() as output:
        with TemporaryDirectory() as source:
            publish.snapshot(Path(source), PRIOR, INPUTS)
            publish.build(Path(source), Path(output), ("migrator",))
        yield Path(output)


def check_path(prior, current):
    """Each earlier store must have real migrations remaining, without any change to the applied prefix."""
    for store in STORES:
        require(0 < len(prior[store]) < len(current[store]))
        require(current[store][:len(prior[store])] == prior[store])


def seed(database):
    """Place only nonredeemable synthetic records in the disposable pre-upgrade schema."""
    for store, schema in installation.SCHEMAS.items():
        database.query(f'INSERT INTO {schema}."OpenIddictTokens" ("Id","Subject","Status","Type") '
                       f"VALUES ('prior-{store}','synthetic-{store}','revoked','refresh_token');", store)


def verify_rows(database):
    """Check every row, its original subject and revocation, without reading any token material."""
    for store, schema in installation.SCHEMAS.items():
        rows = database.query(
            'SELECT "Id", "Subject", "Status", "Type", '
            'CASE WHEN "Payload" IS NULL AND "ReferenceId" IS NULL THEN 1 ELSE 0 END '
            f'FROM {schema}."OpenIddictTokens";', store)
        require(rows == [f"prior-{store}|synthetic-{store}|revoked|refresh_token|1"])


def inventory(database):
    return {store: database.query(histories.INVENTORY, store) for store in STORES}


def verify_tables(before, after):
    """Require all earlier tables and only the reviewed additions in each schema."""
    for store, added in ADDED.items():
        require(before[store] and not added.intersection(before[store]))
        require(sorted(after[store]) == sorted([*before[store], *added]))


def exercise(database, old, root, revision):
    prior = histories.expected(old, PRIOR, database.provider)
    current = histories.expected(root, revision, database.provider)
    check_path(prior, current)
    installation.create_empty(database)
    installation.upgrade(old, database)
    histories.verify(database, prior)
    seed(database)
    verify_rows(database)
    before = inventory(database)
    installation.upgrade(root, database)
    histories.verify(database, current)
    verify_rows(database)
    verify_tables(before, inventory(database))
    installation.check_install(database)


def rehearse(root, revision, digest):
    manifest.verify(root, revision, digest)
    with producer() as old:
        for provider in PORTS:
            with isolated(provider) as database:
                exercise(database, old, root, revision)
            print(f"{provider} prior-schema upgrade verified.", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--revision", required=True)
    parser.add_argument("--digest", required=True)
    args = parser.parse_args()
    rehearse(args.directory, args.revision, args.digest)
