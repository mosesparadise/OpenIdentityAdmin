"""Restore into new databases that can never be selected by packaged application settings."""
import secrets

from . import bootstrap_state, histories, revoked
from .contents import require
from .stores import STORES

TARGETS = {store: "restore_" + store for store in STORES}


class Restored:
    """Route observations for each logical store to its isolated counterpart, without a connection builder."""

    def __init__(self, owner):
        self.owner = owner
        self.provider = owner.provider

    def query(self, sql, database):
        require(database in STORES and TARGETS[database] not in STORES)
        return self.owner.query(sql, TARGETS[database])


def advance(owner, before):
    """Distinguish each source after the dumps from its earlier snapshot."""
    current = {}
    for store in STORES:
        marker = secrets.token_hex(16)
        previous, tables = before[store]
        require(marker != previous)
        owner.query(f"UPDATE ReleaseWitness SET MarkerValue='{marker}';", store)
        current[store] = marker, tables
    histories.verify_continuity(owner, current)
    return current


def verify(database, expected, markers, initialized):
    histories.verify(database, expected)
    histories.verify_continuity(database, markers)
    require(bootstrap_state.fingerprints(database) == initialized)
    revoked.verify_rows(database)


def check(owner, expected, before, initialized, archives):
    revoked.seed(owner)
    revoked.verify_rows(owner)
    with archives(owner) as restore:
        current = advance(owner, before)
        restore()
        verify(Restored(owner), expected, before, initialized)
        verify(owner, expected, current, initialized)
    print(f"{owner.provider} isolated restore and source continuity verified.", flush=True)
