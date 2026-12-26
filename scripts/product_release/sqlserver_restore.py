"""Checksummed native SQL Server backups and restricted, separately placed copies."""
from contextlib import contextmanager
import re

from . import privileges
from .contents import require
from .recovery import TARGETS
from .stores import PLATFORM, SQL_SERVER, STORES, docker

DATA = "/var/opt/mssql/data"
LOGINS = {**privileges.STORE, "bootstrap": PLATFORM, "registration": PLATFORM}
RESTRICTED_USER, NO_DATABASE_USER = "923", "916"


def execute(owner, *args):
    return docker("exec", "--user", "mssql", owner.container, *args)


def verify_files(owner, store, database):
    rows = owner.query(f"SELECT name, type_desc, physical_name FROM sys.master_files "
                       f"WHERE database_id=DB_ID(N'{database}') ORDER BY file_id;")
    require(rows == [f"{store}|ROWS|{DATA}/{database}.mdf", f"{store}_log|LOG|{DATA}/{database}_log.ldf"])


def backup(owner, store, path):
    verify_files(owner, store, store)
    execute(owner, "test", "!", "-e", path)
    owner.query(f"BACKUP DATABASE [{store}] TO DISK=N'{path}' WITH COPY_ONLY, CHECKSUM, STOP_ON_ERROR;")
    execute(owner, "chmod", "600", path)
    require(execute(owner, "stat", "-c", "%a %U", path) == "600 mssql")
    execute(owner, "test", "-s", path)
    metadata = owner.query("SELECT b.database_name, b.type, b.is_copy_only, b.has_backup_checksums, b.is_damaged "
                           "FROM msdb.dbo.backupset b JOIN msdb.dbo.backupmediafamily f ON f.media_set_id=b.media_set_id "
                           f"WHERE f.physical_device_name=N'{path}';")
    require(metadata == [f"{store}|D|1|1|0"])


def preflight(owner, target):
    require(target in TARGETS.values() and target not in STORES)
    require(owner.query(f"SELECT COUNT(*) FROM sys.databases WHERE name=N'{target}';") == ["0"])
    for suffix in (".mdf", "_log.ldf"):
        path = f"{DATA}/{target}{suffix}"
        execute(owner, "test", "!", "-e", path)
        execute(owner, "test", "!", "-L", path)


def restore_pair(owner, directory):
    """Validate both archives before creating either target. Never request destructive replacement."""
    for store, target in TARGETS.items():
        preflight(owner, target)
        owner.query(f"RESTORE VERIFYONLY FROM DISK=N'{directory}/{store}.bak' WITH CHECKSUM, STOP_ON_ERROR;")
    for store, target in TARGETS.items():
        owner.query(f"RESTORE DATABASE [{target}] FROM DISK=N'{directory}/{store}.bak' "
                    f"WITH CHECKSUM, STOP_ON_ERROR, RECOVERY, RESTRICTED_USER, "
                    f"MOVE N'{store}' TO N'{DATA}/{target}.mdf', MOVE N'{store}_log' TO N'{DATA}/{target}_log.ldf';")
        verify_files(owner, store, target)
        verify_isolation(owner, target)
        require(owner.query(f"DBCC CHECKDB (N'{target}') WITH NO_INFOMSGS, ALL_ERRORMSGS;") == [])


@contextmanager
def archives(owner):
    require(owner.provider == SQL_SERVER and owner.user == "sa")
    directory = execute(owner, "mktemp", "-d", "/tmp/release-XXXXXXXXXX")
    require(re.fullmatch(r"/tmp/release-[A-Za-z0-9]{10}", directory))
    try:
        require(execute(owner, "stat", "-c", "%a %U", directory) == "700 mssql")
        for store in STORES:
            backup(owner, store, f"{directory}/{store}.bak")
        yield lambda: restore_pair(owner, directory)
        for target in TARGETS.values():
            verify_isolation(owner, target)
    finally:
        execute(owner, "rm", "-f", *(f"{directory}/{store}.bak" for store in STORES))
        execute(owner, "rmdir", directory)


def verify_isolation(owner, target):
    """Expect a restricted-user denial for a mapped user and an unmapped-login denial across stores."""
    state = owner.query("SELECT DB_NAME(), state_desc, user_access_desc FROM sys.databases WHERE name=DB_NAME(); "
                        "SELECT COUNT(*) FROM sys.database_role_members WHERE role_principal_id=DATABASE_PRINCIPAL_ID('db_owner') "
                        "AND member_principal_id <> DATABASE_PRINCIPAL_ID('dbo');", target)
    require(state == [f"{target}|ONLINE|RESTRICTED_USER", "0"])
    checks, expected = [], []
    for role, source in LOGINS.items():
        name = "release_" + role
        checks.append(f"""EXECUTE AS LOGIN = '{name}';
            EXEC(N'USE [{source}]; SELECT SUSER_SNAME(), DB_NAME(), IS_SRVROLEMEMBER(''sysadmin''),
                 IS_SRVROLEMEMBER(''dbcreator''), HAS_DBACCESS(''{target}'');');
            BEGIN TRY EXEC(N'USE [{target}]; SELECT DB_NAME();'); END TRY
            BEGIN CATCH SELECT ERROR_NUMBER(); END CATCH;
            REVERT;""")
        denial = RESTRICTED_USER if TARGETS[source] == target else NO_DATABASE_USER
        expected.extend([f"{name}|{source}|0|0|0", denial])
    require(owner.query("\n".join(checks)) == expected)
