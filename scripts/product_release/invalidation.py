"""Reproduce lost revocations using only nonredeemable rows in the release rehearsal."""
from dataclasses import dataclass, field
import re
import secrets
from time import time_ns
from uuid import UUID, uuid4

from .contents import require
from .stores import PLATFORM, POSTGRES, SCHEMAS, SESSIONS

TICKS_AT_EPOCH = 621355968000000000
TICKS_PER_SECOND = 10_000_000
ABSOLUTE_SECONDS = 8 * 60 * 60
IDLE_TICKS = 30 * 60 * TICKS_PER_SECOND
PUBLIC_ID = "synthetic-recovery-source"
AUTHORIZATION = "synthetic-recovery-grant"
TOKEN = "synthetic-recovery-record"


def ticks():
    return TICKS_AT_EPOCH + time_ns() // 100


@dataclass(frozen=True, repr=False)
class Scenario:
    subject: str
    digest: str
    created: int
    event: UUID = field(default_factory=uuid4)
    correlation: UUID = field(default_factory=uuid4)

    @property
    def issuer_created(self):
        return (self.created - TICKS_AT_EPOCH) // TICKS_PER_SECOND

    @property
    def absolute(self):
        return self.created + ABSOLUTE_SECONDS * TICKS_PER_SECOND

    @property
    def expires(self):
        return self.created + IDLE_TICKS


def transaction(database, store, sql):
    start = "BEGIN;" if database.provider == POSTGRES else "SET XACT_ABORT ON; BEGIN TRANSACTION;"
    database.query(f"{start}\n{sql}\nCOMMIT;", store)


def ticket_event(case, operation, occurred):
    event, correlation = (case.event, case.correlation) if operation == 1 else (uuid4(), uuid4())
    return f"""INSERT INTO bff."AdminSessionAudit"
      ("Id","CorrelationId","OccurredAt","Operation","Outcome","Digest","Revision")
      VALUES ('{event}','{correlation}',{occurred},{operation},1,'{case.digest}',1);"""


def inert_payload(database):
    return "decode('00','hex')" if database.provider == POSTGRES else "0x00"


def seed(database):
    """Link inert session metadata to the sole disabled account. No credential or real protected bytes."""
    rows = database.query('SELECT "Id" FROM platform."AspNetUsers" WHERE CAST("IsEnabled" AS int)=0;', PLATFORM)
    require(len(rows) == 1 and re.fullmatch(r"[A-Za-z0-9_-]{1,128}", rows[0]))
    case = Scenario(rows[0], secrets.token_hex(32).upper(), ticks())
    disabled = "false" if database.provider == POSTGRES else "0"
    issued = case.issuer_created
    sessions = {
        PLATFORM: f"""INSERT INTO platform."AdministratorSession"
          ("Id","PublicId","UserId","SecurityStamp","Generation","FactorGeneration","Revision","Revoked",
           "AuthenticationMethods","CreatedAt","LastActivityAt","PasswordVerifiedAt","FactorVerifiedAt","ExpiresAt")
          VALUES ('{uuid4()}','{PUBLIC_ID}','{case.subject}','inert',1,1,1,{disabled},
                  'pwd otp',{issued},{issued},{issued},{issued},{issued + ABSOLUTE_SECONDS});""",
        SESSIONS: f"""INSERT INTO bff."AdminSessionTicket"
          ("Digest","Subject","SourceSession","ProtectedTicket","CreatedAt","LastActivityAt",
           "AbsoluteExpiresAt","IdleLifetime","IdleExpiresAt","Revision")
          VALUES ('{case.digest}','{case.subject}','{PUBLIC_ID}',{inert_payload(database)},{case.created},{case.created},
                  {case.absolute},{IDLE_TICKS},{case.expires},1);
          {ticket_event(case, 1, case.created)}""",
    }
    for store, schema in SCHEMAS.items():
        transaction(database, store, f"""
          INSERT INTO {schema}."OpenIddictAuthorizations" ("Id","Subject","Status","Type")
          VALUES ('{AUTHORIZATION}','{case.subject}','valid','ad_hoc');
          INSERT INTO {schema}."OpenIddictTokens" ("Id","AuthorizationId","Subject","Status","Type")
          VALUES ('{TOKEN}','{AUTHORIZATION}','{case.subject}','valid','refresh_token');
          {sessions[store]}""")
    verify(database, case, None)
    return case


def invalidate(database, case):
    """Update only expected fixture rows. Keep one per-store recovery witness in the same transaction."""
    when = ticks()
    require(case.created < when < case.expires)
    revoked = "true" if database.provider == POSTGRES else "1"
    sessions = {
        PLATFORM: f"""UPDATE platform."AdministratorSession" SET "Revoked"={revoked}, "Revision"=2
          WHERE "PublicId"='{PUBLIC_ID}' AND "UserId"='{case.subject}' AND CAST("Revoked" AS int)=0;""",
        SESSIONS: f"""UPDATE bff."AdminSessionTicket" SET "RevokedAt"={when}
          WHERE "Digest"='{case.digest}' AND "RevokedAt" IS NULL;
          {ticket_event(case, 3, when)}""",
    }
    for store, schema in SCHEMAS.items():
        transaction(database, store, f"""
          UPDATE {schema}."OpenIddictTokens" SET "Status"='revoked'
            WHERE "Id"='{TOKEN}' AND "AuthorizationId"='{AUTHORIZATION}' AND "Status"='valid';
          UPDATE {schema}."OpenIddictAuthorizations" SET "Status"='revoked'
            WHERE "Id"='{AUTHORIZATION}' AND "Status"='valid';
          {sessions[store]}
          INSERT INTO ReleaseInvalidation (TicketDigest, RevokedAt) VALUES ('{case.digest}',{when});""")
    verify(database, case, when)
    return when


def verify(database, case, when):
    status = "valid" if when is None else "revoked"
    for store, schema in SCHEMAS.items():
        observed = database.query(f"""
          SELECT COUNT(*) FROM {schema}."OpenIddictAuthorizations";
          SELECT COUNT(*) FROM {schema}."OpenIddictTokens";
          SELECT COUNT(*) FROM {schema}."OpenIddictAuthorizations" a
            JOIN {schema}."OpenIddictTokens" t ON t."AuthorizationId"=a."Id"
            WHERE a."Id"='{AUTHORIZATION}' AND a."Status"='{status}' AND a."Subject"='{case.subject}'
            AND a."Type"='ad_hoc' AND t."Id"='{TOKEN}' AND t."Status"='{status}' AND t."Type"='refresh_token'
            AND t."Subject"='{case.subject}' AND t."Payload" IS NULL AND t."ReferenceId" IS NULL;
          SELECT TicketDigest, RevokedAt FROM ReleaseInvalidation;""", store)
        require(observed == ["1", "2", "1", *([] if when is None else [f"{case.digest}|{when}"])])
    verify_sessions(database, case, when)


def verify_sessions(database, case, when):
    issuer = database.query('SELECT "UserId","PublicId",CAST("Revoked" AS int),"Revision","CreatedAt","ExpiresAt" '
                            'FROM platform."AdministratorSession";', PLATFORM)
    state = "0|1" if when is None else "1|2"
    issued = case.issuer_created
    require(issuer == [f"{case.subject}|{PUBLIC_ID}|{state}|{issued}|{issued + ABSOLUTE_SECONDS}"])
    ticket = database.query('SELECT "Subject","SourceSession","Digest","Revision","CreatedAt","AbsoluteExpiresAt",'
                            '"IdleExpiresAt",COALESCE("RevokedAt",0),'
                            f'CASE WHEN "ProtectedTicket"={inert_payload(database)} THEN 1 ELSE 0 END '
                            'FROM bff."AdminSessionTicket";', SESSIONS)
    binding = f"{case.subject}|{PUBLIC_ID}|{case.digest}|1"
    require(ticket == [f"{binding}|{case.created}|{case.absolute}|{case.expires}|{when or 0}|1"])
    audit = database.query(f"""SELECT "Digest","Operation","Outcome","OccurredAt","Revision",
        CASE WHEN "Id"='{case.event}' THEN 1 ELSE 0 END,
        CASE WHEN "CorrelationId"='{case.correlation}' THEN 1 ELSE 0 END
        FROM bff."AdminSessionAudit" ORDER BY "Operation";
        SELECT COUNT(*) FROM bff."BrowserSessionAudit";""", SESSIONS)
    events = [f"{case.digest}|1|1|{case.created}|1|1|1"]
    if when is not None:
        events.append(f"{case.digest}|3|1|{when}|1|0|0")
    require(audit == [*events, "0"])
