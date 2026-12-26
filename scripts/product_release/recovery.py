"""Restore into new databases that can never be selected by packaged application settings."""
from datetime import datetime, timezone
import secrets
from time import monotonic_ns

from . import bootstrap_state, histories, invalidation, revoked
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
    revoked.verify_rows(database, with_recovery_fixture=True)


SECOND = 1_000_000_000
POINT_LIMIT = 15 * 60 * SECOND
RECOVERY_LIMIT = 60 * 60 * SECOND


def checkpoint():
    return monotonic_ns(), datetime.now(timezone.utc).isoformat(timespec="microseconds")


def evaluate(provider, snapshot, loss, complete):
    """Gate the unrounded monotonic intervals and record separate UTC observations."""
    age = loss[0] - snapshot[0]
    duration = complete[0] - loss[0]
    require(0 < age <= POINT_LIMIT and 0 < duration <= RECOVERY_LIMIT)
    return (f"{provider} isolated recovery snapshot={snapshot[1]} incident={loss[1]} verified={complete[1]} "
            f"point_age_ns={age} recovery_ns={duration}")


def reconcile(owner, expected, before, current, initialized, case, source_time, dependencies):
    restored = Restored(owner)
    verify(restored, expected, before, initialized)
    invalidation.verify(restored, case, None)
    restored_time = invalidation.invalidate(restored, case)
    require(restored_time > source_time)
    dependencies()
    verify(restored, expected, before, initialized)
    invalidation.verify(restored, case, restored_time)
    verify(owner, expected, current, initialized)
    invalidation.verify(owner, case, source_time)


def check(owner, expected, before, initialized, archives, capture):
    revoked.seed(owner)
    revoked.verify_rows(owner)
    case = invalidation.seed(owner)
    snapshot = checkpoint()
    dependencies = capture()
    with archives(owner) as restore:
        current = advance(owner, before)
        source_time = invalidation.invalidate(owner, case)
        loss = checkpoint()
        restore()
        reconcile(owner, expected, before, current, initialized, case, source_time, dependencies)
    return evaluate(owner.provider, snapshot, loss, checkpoint())
