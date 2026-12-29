"""Separate external deployment dependencies from binaries and synthetic rehearsal images."""
from pathlib import Path
import re
from tempfile import TemporaryDirectory

from . import publish, stores
from .contents import require

# Values are accountable review roles. Operators assign individual owners privately.
REQUIRED = {
    stores.PLATFORM: 'OPS', stores.SESSIONS: 'OPS', 'hosting': 'OPS', 'tls': 'OPS', 'secrets': 'SEC',
    'issuer-keys': 'AUTH', 'data-protection': 'AUTH', 'bff-credentials': 'API', 'backup': 'OPS',
    'logging': 'OPS', 'evidence-storage': 'SEC',
}
CONDITIONAL = {
    'trusted-proxy': 'OPS', 'recovery-mail': 'DATA', 'external-oidc': 'AUTH',
    'audit-delivery': 'DATA', 'telemetry-export': 'OPS',
}
ROLES = {**REQUIRED, **CONDITIONAL}


def inventory(revision, digest):
    """Retain exact native exercise references without inferring production database versions."""
    require(re.fullmatch('[0-9a-f]{40}', revision) and re.fullmatch('[0-9a-f]{64}', digest))
    native = stores.native
    require(stores.PORTS.keys() == native.SETUPS.keys() == {stores.POSTGRES, stores.SQL_SERVER})
    paths = {k: v.relative_to(native.ROOT).as_posix() for k, v in native.SETUPS.items()}
    with TemporaryDirectory() as directory:
        publish.snapshot(Path(directory), revision, tuple(paths.values()))
        profiles = {key: {'exerciseImage': native.image_reference(key, (Path(directory) / path).read_text()),
                          'stores': list(stores.STORES)} for key, path in paths.items()}
    components = {name: {'role': role, 'conditional': name in CONDITIONAL, 'status': 'missing'}
                  for name, role in ROLES.items()}
    return {'schema': 1, 'revision': revision, 'release': digest, 'profiles': profiles, 'components': components}
