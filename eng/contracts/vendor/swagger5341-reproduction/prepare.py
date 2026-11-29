#!/usr/bin/env python3
"""Stage the reviewed Swagger reconstruction in a new private directory, or verify its outputs.

This helper performs no network request and executes no package installation/build.
It leaves the original evidence scripts unchanged. See README.md for build commands.
"""
import argparse
import hashlib
import io
import json
import re
from pathlib import Path, PurePosixPath
import subprocess
import tarfile
import zipfile

HERE = Path(__file__).resolve().parent
RECEIPT = json.loads((HERE / 'feasibility-receipt.json').read_text())
COMMIT = RECEIPT['source']['buildCommit']
ASSETS = {'swagger-ui-bundle.js': 'rebuilt', 'swagger-ui-standalone-preset.js': 'rebuilt-standalone',
          'swagger-ui.js': 'rebuilt-core', 'swagger-ui.css': 'rebuilt-stylesheets'}


def sha(data):
    return hashlib.sha256(data).hexdigest()


def verify(root):
    for asset in RECEIPT['reproduction']['assets']:
        path = root / ASSETS[asset['name']] / asset['name']
        if sha(path.read_bytes()) != asset['sha256']:
            raise ValueError(f'Unexpected reconstructed bytes: {path}')
    print('All four reconstructed assets match the reviewed official bytes.')


def stage(root, source, npm_archive):
    if not re.fullmatch(r'/[A-Za-z0-9_./-]+', root.as_posix()):
        raise ValueError('Use a scratch path containing only letters, digits, slash, dot, underscore or hyphen.')
    if root.exists():
        raise ValueError('Destination must be a new directory; existing paths are never overwritten.')
    npm_bytes = npm_archive.read_bytes()
    if sha(npm_bytes) != RECEIPT['originalEvidence']['npmTarballSha256']:
        raise ValueError('Unexpected official npm archive digest.')
    # Read the exact Git object, independent of the checkout working tree.
    source_bytes = subprocess.check_output(['git', '-C', str(source), 'archive', '--format=tar', COMMIT])
    staged_scripts = {}
    for name in ['rebuild.cjs', 'rebuild-other.cjs', 'inventory.py']:
        original = (HERE / name).read_bytes()
        if sha(original) != RECEIPT['receiptSha256'][name]:
            raise ValueError(f'Changed historical evidence script: {name}')
        staged_scripts[name] = original.decode().replace('/tmp/swagger-independent', root.as_posix())
    root.mkdir(parents=False, exist_ok=False)
    src = root / 'source'
    src.mkdir()
    with tarfile.open(fileobj=io.BytesIO(source_bytes), mode='r:') as archive:
        for member in archive:
            rel = PurePosixPath(member.name)
            if rel.is_absolute() or '..' in rel.parts:
                raise ValueError('Unsafe source archive path.')
            if member.isdir():
                continue
            if not member.isfile():
                raise ValueError(f'Nonregular source archive entry requires review: {member.name}')
            path = src.joinpath(*rel.parts)
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(archive.extractfile(member).read())
    if sha((src / 'package-lock.json').read_bytes()) != RECEIPT['source']['buildLockSha256']:
        raise ValueError('Unexpected original lock digest.')
    for name, text in staged_scripts.items():
        (root / name).write_text(text)
    # Inventory scripts expect a ZIP of official dist outputs. Use the verified
    # npm reference so replay does not depend on GitHub artifact retention.
    with tarfile.open(fileobj=io.BytesIO(npm_bytes), mode='r:gz') as archive:
        with zipfile.ZipFile(root / 'original-dist.zip', 'w') as zipped:
            for name in ASSETS:
                data = archive.extractfile('package/' + name).read()
                expected = next(x['sha256'] for x in RECEIPT['reproduction']['assets'] if x['name'] == name)
                if sha(data) != expected:
                    raise ValueError(f'Unexpected official npm reference: {name}')
                zipped.writestr(name, data)
    print(f'Staged pinned source and portable script copies in {root}. No build was run.')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('destination', type=Path)
    parser.add_argument('--source-repository', type=Path)
    parser.add_argument('--npm-archive', type=Path)
    parser.add_argument('--verify-only', action='store_true')
    args = parser.parse_args()
    root = args.destination.resolve()
    if args.verify_only:
        verify(root)
    elif args.source_repository and args.npm_archive:
        stage(root, args.source_repository.resolve(), args.npm_archive.resolve())
    else:
        parser.error('Staging requires --source-repository and --npm-archive.')


if __name__ == '__main__':
    main()
