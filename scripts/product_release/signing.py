"""Detached Ed25519 signatures over canonical in-toto statement bytes using the system OpenSSL provider."""
from contextlib import contextmanager
import hashlib
import os
from pathlib import Path
import subprocess

from assurance import private
from . import provenance
from .contents import require

SIGNATURE = 'product.provenance.sig'
SIGNATURE_BYTES = 64
TIMEOUT = 30
KEY_LIMIT = 8192
OPENSSL = '/usr/bin/openssl'


def openssl(*args, data, descriptors=()):
    """Send key material on standard input. Never forward command diagnostics or secret data."""
    return subprocess.run([OPENSSL, *args], input=data, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
                          env={'PATH': '/usr/bin:/bin', 'LC_ALL': 'C'}, pass_fds=descriptors,
                          check=True, timeout=TIMEOUT).stdout


@contextmanager
def memory(data):
    """Supply seekable Linux descriptors for OpenSSL one-shot input without creating a named file."""
    with os.fdopen(os.memfd_create('release-evidence'), 'w+b') as stream:
        stream.write(data)
        stream.seek(0)
        yield stream.fileno()


def key(path, directory):
    path = Path(path).absolute()
    require(not path.is_relative_to(directory.resolve()))
    with private.protected(path, KEY_LIMIT) as stream:
        return stream.read(KEY_LIMIT + 1)


def trust(public, fingerprint):
    require(hashlib.sha256(public).hexdigest() == private.hexadecimal(fingerprint))
    require(openssl('pkey', '-pubin', '-pubout', data=public) == public)
    description = openssl('pkey', '-pubin', '-noout', '-text_pub', data=public)
    require(description.startswith(b'ED25519 Public-Key:'))


def verify_bytes(public, message, signature):
    require(len(signature) == SIGNATURE_BYTES)
    with memory(message) as body, memory(signature) as proof:
        openssl('pkeyutl', '-verify', '-rawin', '-pubin', '-inkey', '/dev/stdin', '-in', f'/proc/self/fd/{body}',
                '-sigfile', f'/proc/self/fd/{proof}', data=public, descriptors=(body, proof))


def statement(root, revision, release, expected):
    """Check the exact bytes passed to OpenSSL against both the independent digest and the reconstructed build."""
    require(provenance.verify(root, revision, release, private.hexadecimal(expected)) == expected)
    with private.protected(root.parent / provenance.STATEMENT, provenance.REPORT_LIMIT) as stream:
        message = stream.read(provenance.REPORT_LIMIT + 1)
    require(hashlib.sha256(message).hexdigest() == expected)
    return message


def sign(root, revision, release, expected, fingerprint, private_key):
    message = statement(root, revision, release, expected)
    secret = key(private_key, root.parent)
    public = openssl('pkey', '-pubout', '-passin', 'pass:', data=secret)
    trust(public, fingerprint)
    with memory(message) as body:
        signature = openssl('pkeyutl', '-sign', '-rawin', '-inkey', '/dev/stdin', '-passin', 'pass:',
                            '-in', f'/proc/self/fd/{body}', data=secret, descriptors=(body,))
    verify_bytes(public, message, signature)
    path = root.parent / SIGNATURE
    with os.fdopen(os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600), 'wb') as stream:
        stream.write(signature)


def verify(root, revision, release, expected, fingerprint, public_key):
    public = key(public_key, root.parent)
    trust(public, fingerprint)
    message = statement(root, revision, release, expected)
    verify_bytes(public, message, private.read_bytes(root.parent / SIGNATURE))
