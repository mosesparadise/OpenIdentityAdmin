"""Sign or verify a private release using an external key and independently retained anchors."""
from pathlib import Path
import subprocess
import sys

from assurance import private
from product_release import signing


def main(args):
    try:
        operation, root, revision, release, expected, fingerprint, key = args
        action = {'sign': signing.sign, 'verify': signing.verify}[operation]
        action(Path(root), revision, release, expected, fingerprint, Path(key))
    except (*private.ERRORS, subprocess.SubprocessError):
        print('Release signature or evidence unavailable or invalid.', file=sys.stderr)
        return 1
    print('Release statement signed.' if operation == 'sign' else 'Release statement and signature verified.')
    return 0


if __name__ == '__main__':
    raise SystemExit(main(sys.argv[1:]))
