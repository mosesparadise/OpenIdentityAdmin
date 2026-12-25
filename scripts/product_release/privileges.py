"""Exercise distinct runtime logins against disposable installed stores. Never configure an external server."""
import secrets

from . import histories
from .contents import require
from .stores import PLATFORM, POSTGRES, SESSIONS

STORE = {"issuer": PLATFORM, "api": PLATFORM, "worker": PLATFORM, "bff": SESSIONS}
APPLICATIONS = 'platform."OpenIddictApplications"'
RESERVATIONS = 'platform."ClosedAccountSubject"'
WRITES = {"issuer": 'platform."OpenIddictTokens"', "api": APPLICATIONS,
          "worker": 'platform."ConfigurationIssue"', "bff": 'bff."OpenIddictTokens"'}
CROSS_READ = {PLATFORM: 'platform."AspNetUsers"', SESSIONS: 'bff."AdminSessionTicket"'}


def restricted(owner, name, store, grants):
    """Create one fixed test principal scoped to a single installed database."""
    require(name in {"release_" + role for role in (*STORE, "bootstrap", "registration")})
    require(store in (PLATFORM, SESSIONS))
    password = "Run7" + secrets.token_hex(25)
    if owner.provider == POSTGRES:
        schema = "bff" if store == SESSIONS else "platform"
        setup = (f"CREATE ROLE {name} LOGIN PASSWORD '{password}';"
                 f"GRANT USAGE ON SCHEMA {schema} TO {name};")
    else:
        owner.query(f"CREATE LOGIN {name} WITH PASSWORD='{password}';")
        setup = f"CREATE USER {name} FOR LOGIN {name};"
    owner.query("\n".join([setup, f"GRANT SELECT ON {histories.HISTORY[store]} TO {name};", *grants]), store)
    return owner.login(name, password)


def provision(owner, role):
    """Grant only the capabilities exercised here, using the operator connection in the disposable engine."""
    store = STORE[role]
    name = "release_" + role
    grants = [f"GRANT SELECT, INSERT, UPDATE, DELETE ON {WRITES[role]} TO {name};"]
    if store == PLATFORM:
        grants.append(f"GRANT SELECT ON {RESERVATIONS} TO {name};")
        if role == "api":
            grants.append(f"GRANT INSERT ON {RESERVATIONS} TO {name};")
        else:
            grants.append(f"GRANT SELECT ON {APPLICATIONS} TO {name};")
    if role == "worker":
        for table in ("ApplicationGrantJob", "SubjectGrantJob", "CatalogueDeletion", "AccountDeletionJob"):
            grants.append(f'GRANT SELECT ON platform."{table}" TO {name};')
        for table in ("ResetCooldown", "RegistrationRequest", "LocalIdentitySession"):
            grants.append(f'GRANT SELECT, DELETE ON platform."{table}" TO {name};')
    return restricted(owner, name, store, grants)


def identify(login, role, expected):
    """Check the login, effective identity, target database and exact history through runtime credentials."""
    store = STORE[role]
    who = ("SELECT session_user, current_user, current_database();" if login.provider == POSTGRES
           else "SELECT ORIGINAL_LOGIN(), USER_NAME(), DB_NAME();")
    name = "release_" + role
    require(login.query(who, store) == [f"{name}|{name}|{store}"])
    query = f'SELECT "MigrationId", "ProductVersion" FROM {histories.HISTORY[store]} ORDER BY "MigrationId";'
    require(login.query(query, store) == expected[store])


def exercise_write(login, role):
    """Observe representative inserts, updates and deletes inside a transaction which never commits."""
    table = WRITES[role]
    key = '"ApplicationId"' if role == "worker" else '"Id"'
    if role == "worker":
        insert = ('("ApplicationId","Rule","Version","Reason","FirstSeenAt","OpenedAt","LastSeenAt","Occurrences") '
                  "VALUES ('probe',1,1,'synthetic',1,1,1,1)")
        change = '"Occurrences"=2'
    elif role == "api":
        insert = """("Id","ClientId","ClientType") VALUES ('probe','probe','public')"""
        change = '"ClientId"=\'updated\''
    else:
        insert = """("Id","Status","Type") VALUES ('probe','revoked','refresh_token')"""
        change = '"Type"=\'synthetic\''
    reserve = ""
    if role == "api":
        reserve = f"""INSERT INTO {RESERVATIONS} ("SubjectId") VALUES ('probe');
            SELECT COUNT(*) FROM {RESERVATIONS} WHERE "SubjectId"='probe';"""
    sql = f"""BEGIN TRANSACTION;
        INSERT INTO {table} {insert};
        UPDATE {table} SET {change} WHERE {key}='probe';
        SELECT COUNT(*) FROM {table} WHERE {change};
        DELETE FROM {table} WHERE {key}='probe' AND {change};
        SELECT COUNT(*) FROM {table};
        {reserve}
        ROLLBACK;"""
    require(login.query(sql, STORE[role]) == (["1", "0", "1"] if reserve else ["1", "0"]))


def denied(login, store, statement, numbers):
    """Catch only engine permission errors. Missing objects, outages and successful commands fail the rehearsal."""
    if login.provider == POSTGRES:
        sql = f"""DO $probe$ BEGIN
            {statement};
            RAISE EXCEPTION 'Permission unexpectedly granted';
            EXCEPTION WHEN insufficient_privilege THEN NULL;
        END $probe$;
        SELECT 'denied';"""
    else:
        escaped = statement.replace("'", "''")
        sql = f"""BEGIN TRY
            EXEC(N'{escaped}');
            THROW 51000, 'Permission unexpectedly granted', 1;
        END TRY
        BEGIN CATCH
            IF ERROR_NUMBER() NOT IN ({numbers}) THROW;
            SELECT 'denied';
        END CATCH;"""
    require(login.query(sql, store) == ["denied"])


def store_boundaries(login, store):
    history = histories.HISTORY[store]
    schema = "bff" if store == SESSIONS else "platform"
    denied(login, store, f"CREATE TABLE {schema}.DeniedProbe (id int)", "262,2760")
    denied(login, store, f"INSERT INTO {history} SELECT * FROM {history} WHERE 1=0", "229")
    denied(login, store, f'UPDATE {history} SET "ProductVersion"="ProductVersion" WHERE 1=0', "229")
    denied(login, store, f"DELETE FROM {history} WHERE 1=0", "229")
    if store == PLATFORM:
        denied(login, store, f'UPDATE {RESERVATIONS} SET "SubjectId"="SubjectId" WHERE 1=0', "229")
        denied(login, store, f"DELETE FROM {RESERVATIONS} WHERE 1=0", "229")
    other = PLATFORM if store == SESSIONS else SESSIONS
    if login.provider == POSTGRES:
        denied(login, other, f"PERFORM COUNT(*) FROM {CROSS_READ[other]}", "")
    else:
        denied(login, store, f"SELECT COUNT(*) FROM {other}.{CROSS_READ[other]}", "916")


def check(owner, expected):
    """Confirm targets exist as owner and require real successful logins on both sides of every denial series."""
    for store, table in CROSS_READ.items():
        require(owner.query(f"SELECT COUNT(*) FROM {table};", store) == ["0"])
    logins = {}
    for role in STORE:
        login = logins[role] = provision(owner, role)
        identify(login, role, expected)
        exercise_write(login, role)
        store_boundaries(login, STORE[role])
        if role in ("issuer", "worker"):
            require(login.query(f"SELECT COUNT(*) FROM {APPLICATIONS};", PLATFORM) == ["0"])
            denied(login, PLATFORM, f"DELETE FROM {APPLICATIONS} WHERE 1=0", "229")
        identify(login, role, expected)
        require(owner.query(f"SELECT COUNT(*) FROM {WRITES[role]};", STORE[role]) == ["0"])
    require(owner.query(f"SELECT COUNT(*) FROM {RESERVATIONS};", PLATFORM) == ["0"])
    histories.verify(owner, expected)
    return logins
