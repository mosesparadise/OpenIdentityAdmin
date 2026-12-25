"""Inert synthetic token history shared by upgrade and recovery exercises."""
from .contents import require
from .stores import SCHEMAS


def seed(database):
    """Place only nonredeemable synthetic records in the disposable schema."""
    for store, schema in SCHEMAS.items():
        database.query(f'INSERT INTO {schema}."OpenIddictTokens" ("Id","Subject","Status","Type") '
                       f"VALUES ('prior-{store}','synthetic-{store}','revoked','refresh_token');", store)


def verify_rows(database):
    """Check every row, its original subject and revocation, without reading any token material."""
    for store, schema in SCHEMAS.items():
        rows = database.query(
            'SELECT "Id", "Subject", "Status", "Type", '
            'CASE WHEN "Payload" IS NULL AND "ReferenceId" IS NULL THEN 1 ELSE 0 END '
            f'FROM {schema}."OpenIddictTokens";', store)
        require(rows == [f"prior-{store}|synthetic-{store}|revoked|refresh_token|1"])
