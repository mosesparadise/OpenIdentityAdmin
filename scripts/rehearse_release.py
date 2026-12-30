"""Exercise the real publication and detached signature paths without using or retaining signing credentials."""
import hashlib
import os
from pathlib import Path
import signal
import subprocess
import sys
from tempfile import TemporaryDirectory

import prepare_release
from product_release import publish, signing
from product_release.contents import require

STEP_LIMIT = 300
ASSET_LIMIT = 4 * 180 + 60  # Four independent SDK inspections and startup overhead.


def write(path, data):
    with os.fdopen(os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600), 'wb') as stream:
        stream.write(data)


def command(script, *args):
    """Run the same offline entry points used by independent release operators."""
    limit = ASSET_LIMIT if script == 'test_release_assets.py' else STEP_LIMIT
    invocation = [sys.executable, str(publish.ROOT / 'scripts' / script), *args]
    with subprocess.Popen(invocation, cwd=publish.ROOT, start_new_session=True) as process:
        try:
            status = process.wait(timeout=limit)
        except (subprocess.TimeoutExpired, KeyboardInterrupt):
            try:
                os.killpg(process.pid, signal.SIGKILL)
            except ProcessLookupError:
                pass
            process.wait()
            raise
        if status:
            raise subprocess.CalledProcessError(status, script)


def exercise(root, anchors):
    """Keep only the disposable public key for the independent verification process."""
    with TemporaryDirectory() as verification:
        public = Path(verification) / 'rehearsal.pub'
        with TemporaryDirectory() as signing_area:
            secret = Path(signing_area) / 'rehearsal.key'
            write(secret, signing.openssl('genpkey', '-algorithm', 'Ed25519', data=b''))
            public_bytes = signing.openssl('pkey', '-pubout', data=secret.read_bytes())
            write(public, public_bytes)
            fingerprint = hashlib.sha256(public_bytes).hexdigest()
            command('sign_release.py', 'sign', root, *anchors, fingerprint, secret)
        require(not secret.exists())
        command('sign_release.py', 'verify', root, *anchors, fingerprint, public)


def rehearse():
    with TemporaryDirectory() as private:
        directory = Path(private).resolve()
        require(not directory.is_relative_to(publish.ROOT))
        hosts = directory / 'hosts'
        anchors = prepare_release.prepare(hosts)
        command('test_release_contents.py', hosts)
        command('test_release_assets.py', hosts)
        exercise(hosts, anchors)
    print('Disposable release signature verified. Private rehearsal workspace removed.')


if __name__ == '__main__':
    rehearse()
