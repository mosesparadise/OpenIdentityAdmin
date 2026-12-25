"""Observe administrator bootstrap without exporting credential or registration contents."""
import re

from .contents import require
from .stores import PLATFORM, POSTGRES, SESSIONS

USER = "pending@example.test"
ACTOR = "synthetic-release-operator"
CALLBACK = "https://admin.example.test/authentication/callback"
ACCOUNT = ("AspNetUsers", "AdministratorBootstrapReceipt", "AdministratorEnrollment",
           "AdministratorAuthentication", "AspNetUserRoles")
PROTOCOL = ("AdministratorProtocolProfile", "OpenIddictApplications", "OpenIddictScopes")
EMPTY = ("AdministratorFactor", "AdministratorRecoveryCode", "AdministratorSession",
         "LocalIdentitySession", "AspNetUserTokens", "OpenIddictTokens")
ACCOUNT_ROWS = (*ACCOUNT, "AspNetRoles", "AspNetRoleClaims")
OBSERVED = (*ACCOUNT_ROWS, *PROTOCOL, "AdministratorGovernance", "SecurityAuditIntent")


def fingerprints(owner, tables=OBSERVED):
    """Compare per-row digests in process only, including the original password hash and audit data."""
    if owner.provider == POSTGRES:
        digest = "encode(sha256(convert_to(row_to_json(r)::text, 'UTF8')), 'hex')"
    else:
        digest = ("CONVERT(varchar(64), HASHBYTES('SHA2_256', "
                  "(SELECT r.* FOR JSON PATH, INCLUDE_NULL_VALUES, WITHOUT_ARRAY_WRAPPER)), 2)")
    sql = "\n".join(f'SELECT {digest} FROM platform."{table}" r ORDER BY 1;' for table in tables)
    rows = owner.query(sql, PLATFORM)
    require(rows and all(re.fullmatch("[0-9a-fA-F]{64}", value) for value in rows))
    return rows


def count(owner, tables, expected):
    sql = "\n".join(f'SELECT COUNT(*) FROM platform."{table}";' for table in tables)
    require(owner.query(sql, PLATFORM) == [str(expected)] * len(tables))


def inert(owner):
    count(owner, EMPTY, 0)
    require(owner.query('SELECT COUNT(*) FROM bff."AdminSessionTicket";', SESSIONS) == ["0"])


def empty(owner):
    count(owner, (*ACCOUNT, *PROTOCOL, "AspNetRoles", "AspNetRoleClaims", "SecurityAuditIntent"), 0)
    require(owner.query('SELECT CAST("BootstrapConsumed" AS int), "Revision" FROM platform."AdministratorGovernance";',
                        PLATFORM) == ["0|0"])
    inert(owner)


def ordinal(owner):
    """Compare mixed native and product identifier columns with the provider's ordinal collation."""
    return 'COLLATE "C"' if owner.provider == POSTGRES else "COLLATE Latin1_General_100_BIN2"


def account(owner, operation):
    """A single consumed receipt, membership and success audit must be linked to the same inert user."""
    count(owner, (*ACCOUNT, "SecurityAuditIntent"), 1)
    count(owner, PROTOCOL, 0)
    roles = owner.query('SELECT "Name" FROM platform."AspNetRoles" ORDER BY "Name";', PLATFORM)
    require(roles == ["ApplicationAdministrator", "Auditor", "IdentityAdministrator", "PlatformAdministrator"])
    sql = f"""SELECT COUNT(*) FROM platform."AspNetUsers" u
      JOIN platform."AdministratorEnrollment" e ON e."UserId"=u."Id" {ordinal(owner)}
      JOIN platform."AdministratorAuthentication" a ON a."UserId"=u."Id" {ordinal(owner)}
      JOIN platform."AdministratorBootstrapReceipt" r ON r."UserId"=u."Id" {ordinal(owner)}
      JOIN platform."AspNetUserRoles" m ON m."UserId"=u."Id" {ordinal(owner)}
      JOIN platform."AspNetRoles" p ON p."Id"=m."RoleId"
      JOIN platform."SecurityAuditIntent" s ON s."TargetId"=u."Id" {ordinal(owner)} AND s."CorrelationId"=r."OperationId"
      WHERE u."UserName"='{USER}' AND r."OriginalNormalizedUserName"='{USER.upper()}'
      AND r."OperationId"='{operation}' AND r."BundleVersion"=4 AND p."Name"='PlatformAdministrator'
      AND e."State"='Pending' AND e."Revision"=0 AND CAST(u."IsEnabled" AS int)=0
      AND CAST(u."LockoutEnabled" AS int)=1 AND CAST(u."TwoFactorEnabled" AS int)=0
      AND CAST(u."EmailConfirmed" AS int)=0 AND u."PasswordHash"<>'' AND u."SecurityStamp"<>''
      AND s."Event"='administrator-initialization' AND s."Outcome"='enrollment-pending'
      AND s."ActorId"='{ACTOR}' AND s."ActorType"='deployment-operator' AND s."TargetType"='user';
      SELECT CAST("BootstrapConsumed" AS int), "Revision" FROM platform."AdministratorGovernance";"""
    require(owner.query(sql, PLATFORM) == ["1", "1|1"])
    inert(owner)


def protocol(owner, operation, fingerprint):
    count(owner, PROTOCOL, 1)
    count(owner, ("SecurityAuditIntent",), 2)
    sql = f"""SELECT COUNT(*) FROM platform."AdministratorProtocolProfile" p
      JOIN platform."OpenIddictApplications" a ON a."Id"=p."ApplicationId" {ordinal(owner)}
      JOIN platform."OpenIddictScopes" s ON s."Id"=p."ScopeId" {ordinal(owner)}
      WHERE p."Id"=1 AND a."ClientId"='identity-admin-bff' AND a."ClientType"='confidential'
      AND s."Name"='identity.admin' AND p."RedirectUri"='{CALLBACK}'
      AND p."PublicKeyFingerprint"='{fingerprint}' AND CAST(p."Enabled" AS int)=1 AND p."Revision"=1;
      SELECT COUNT(*) FROM platform."SecurityAuditIntent" WHERE "Event"='administrator-protocol-initialization'
      AND "ActorType"='deployment-operator' AND "TargetType"='administrator-protocol-profile'
      AND "TargetId"='1' AND "RelatedCorrelationId" IS NULL
      AND "CorrelationId"='{operation}' AND "ActorId"='{ACTOR}' AND "Outcome"='created-revision-1';"""
    require(owner.query(sql, PLATFORM) == ["1", "1"])
    inert(owner)
