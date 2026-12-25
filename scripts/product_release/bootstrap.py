"""Rehearse the two explicit one-shot commands without disclosing or persisting operator inputs."""
import base64
import hashlib
import json
import os
import secrets
import subprocess
import uuid

from . import bootstrap_state as state
from . import privileges
from .contents import HOSTS, require
from .stores import PLATFORM

ACCOUNT = "initialize-administrator"
PROTOCOL = "initialize-administrator-protocol"
REJECTED = (2, "Invalid administrator bootstrap input.")
CONFLICT = (1, "Administrator bootstrap failed. Check restricted operational diagnostics.")
INVALID_PROTOCOL = (2, "Invalid administrator protocol initialization input.")
CONFLICT_PROTOCOL = (1, "Administrator protocol initialization failed. Check restricted operational diagnostics.")


def operator(owner, operation):
    """Keep authority to create the administrator separate from application registration rights."""
    require(operation in (ACCOUNT, PROTOCOL))
    name = "release_bootstrap" if operation == ACCOUNT else "release_registration"
    grants = [f'GRANT SELECT, UPDATE ON platform."AdministratorGovernance" TO {name};',
              f'GRANT INSERT ON platform."SecurityAuditIntent" TO {name};']
    if operation == ACCOUNT:
        # Native Identity locks the existing subject gate and checks reservations on user creation.
        grants.extend([f'GRANT SELECT, UPDATE ON platform."PilotProtocolGate" TO {name};',
                       f'GRANT SELECT ON platform."ClosedAccountSubject" TO {name};'])
        for table in ("AspNetUsers", "AspNetRoles"):
            grants.append(f'GRANT SELECT, INSERT, UPDATE ON platform."{table}" TO {name};')
        for table in ("AspNetRoleClaims", "AspNetUserRoles", "AdministratorBootstrapReceipt",
                      "AdministratorEnrollment", "AdministratorAuthentication"):
            grants.append(f'GRANT SELECT, INSERT ON platform."{table}" TO {name};')
    else:
        grants.append(f'GRANT SELECT, INSERT, UPDATE ON platform."AdministratorProtocolProfile" TO {name};')
        for table in ("OpenIddictApplications", "OpenIddictScopes"):
            grants.append(f'GRANT SELECT, INSERT ON platform."{table}" TO {name};')
    login = privileges.restricted(owner, name, PLATFORM, grants)
    privileges.store_boundaries(login, PLATFORM)
    protected = 'platform."AspNetUsers"' if operation == PROTOCOL else privileges.APPLICATIONS
    privileges.denied(login, PLATFORM, f'UPDATE {protected} SET "Id"="Id" WHERE 1=0', "229")
    return login


def invoke(root, login, operation, document, outcome):
    """Only send synthetic input over a private pipe. A terminal receives no bytes and must be refused."""
    env = {"PATH": os.environ["PATH"], "DOTNET_ENVIRONMENT": "Production", "DOTNET_EnableDiagnostics": "0",
           "Database__Provider": login.provider, "ConnectionStrings__platform": login.connection(PLATFORM),
           "Operation": operation, "LocalDevelopment__ProvisionRuntimeRoles": "false"}
    command = ["dotnet", HOSTS["migrator"] + ".dll"]
    options = dict(cwd=root / "migrator", env=env, capture_output=True, check=False)
    if document is None:
        master, slave = os.openpty()
        try:
            result = subprocess.run(command, stdin=slave, timeout=30, **options)
        finally:
            os.close(slave)
            os.close(master)
    else:
        result = subprocess.run(command, input=json.dumps(document).encode(), timeout=210, **options)
    status, message = outcome
    line = (message + "\n").encode()
    if (result.returncode, result.stdout, result.stderr) != (status, b"" if status else line, line if status else b""):
        if result.returncode != status:
            raise RuntimeError(f"Unexpected bootstrap exit code {result.returncode}, expected {status}")
        raise RuntimeError("Unexpected bootstrap command output")


def public_key():
    """Keep a disposable private key in memory and submit only the public JWK."""
    private = subprocess.run(["openssl", "genpkey", "-algorithm", "RSA", "-pkeyopt", "rsa_keygen_bits:3072"],
                             capture_output=True, check=True, timeout=60).stdout
    value = subprocess.run(["openssl", "rsa", "-modulus", "-noout"], input=private,
                           capture_output=True, check=True, timeout=15).stdout
    modulus = bytes.fromhex(value.decode().strip().removeprefix("Modulus="))
    require(len(modulus) == 384)
    return {"kty": "RSA", "kid": "release-probe", "alg": "RS256", "use": "sig",
            "n": base64.urlsafe_b64encode(modulus).decode().rstrip("="), "e": "AQAB"}


def administrator(root, owner, login):
    request = {"operationId": str(uuid.uuid4()), "operatorReference": state.ACTOR,
               "userName": state.USER, "password": secrets.token_urlsafe(40)}
    before = state.fingerprints(owner)
    for invalid in (None, {**request, "unexpected": "reject"}):
        invoke(root, login, ACCOUNT, invalid, REJECTED)
        state.empty(owner)
        require(state.fingerprints(owner) == before)
    invoke(root, login, ACCOUNT, request, (0, "Administrator enrollment initialized."))
    state.account(owner, request["operationId"])
    after = state.fingerprints(owner)
    for change, expected in (({"password": secrets.token_urlsafe(40)}, (0, "Administrator bootstrap already initialized.")),
                             ({"operationId": str(uuid.uuid4())}, CONFLICT), ({"userName": "other@example.test"}, CONFLICT)):
        invoke(root, login, ACCOUNT, {**request, **change}, expected)
        require(state.fingerprints(owner) == after)
    state.inert(owner)


def registration(root, owner, login):
    key = public_key()
    fingerprint = hashlib.sha256(json.dumps(key, separators=(",", ":")).encode()).hexdigest()
    request = {"operationId": str(uuid.uuid4()), "operatorReference": state.ACTOR,
               "redirectUri": state.CALLBACK, "publicKey": key}
    before = state.fingerprints(owner)
    for invalid in (None, {**request, "redirectUri": state.CALLBACK.replace("https:", "http:")}):
        invoke(root, login, PROTOCOL, invalid, INVALID_PROTOCOL)
        require(state.fingerprints(owner) == before)
    invoke(root, login, PROTOCOL, request, (0, "Administrator protocol registration initialized."))
    state.protocol(owner, request["operationId"], fingerprint)
    after = state.fingerprints(owner)
    invoke(root, login, PROTOCOL, request, (0, "Administrator protocol registration already initialized."))
    require(state.fingerprints(owner) == after)
    invoke(root, login, PROTOCOL, {**request, "redirectUri": state.CALLBACK + "-other"}, CONFLICT_PROTOCOL)
    require(state.fingerprints(owner) == after)
    state.inert(owner)


def check(root, owner):
    state.empty(owner)
    administrator(root, owner, operator(owner, ACCOUNT))
    original = state.fingerprints(owner, state.ACCOUNT_ROWS)
    registration(root, owner, operator(owner, PROTOCOL))
    require(state.fingerprints(owner, state.ACCOUNT_ROWS) == original)
