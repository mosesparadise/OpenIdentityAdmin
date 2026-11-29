#!/usr/bin/env python3
"""Replay Scalar's pinned UMD from the release sources and integrity-checked sibling distributions.

Requires Python 3.12+, PyYAML, Node.js 24 and pnpm 11.19.0. Run with --help for the
accepted local archives. Without archives the script fetches the pinned public inputs.
"""
import argparse
import gzip
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import subprocess
import tarfile
import urllib.request

import yaml


HERE = Path(__file__).resolve().parent
PROOF = json.loads((HERE / 'proof.json').read_text())
API = 'packages/api-reference'
TOOLS = {'vite', '@vitejs/plugin-vue', '@tailwindcss/vite', 'rollup-plugin-webpack-stats', 'vite-plugin-css-injected-by-js'}


def digest(data):
    return hashlib.sha256(data).hexdigest()


def archive(record, cached, scratch, offline):
    if cached and cached.is_file():
        result = cached
    else:
        result = scratch / (record['sha256'] + '.tgz')
        if not result.exists():
            if offline:
                raise ValueError(f'Missing offline archive {record["sha256"]}')
            with urllib.request.urlopen(record['url'], timeout=90) as response:
                result.write_bytes(response.read())
    if digest(result.read_bytes()) != record['sha256']:
        raise ValueError(f"Bad archive digest {result.name}")
    return result


def extract(path, output, include):
    with tarfile.open(path) as entries:
        for member in entries:
            if not member.isfile() or '/' not in member.name:
                continue
            rel = PurePosixPath(member.name.split('/', 1)[1])
            if rel.is_absolute() or '..' in rel.parts:
                raise ValueError('Invalid archive path')
            if include(rel):
                dest = output / rel
                dest.parent.mkdir(parents=True, exist_ok=True)
                dest.write_bytes(entries.extractfile(member).read())


def write_yaml(path, value):
    path.write_text(yaml.safe_dump(value, sort_keys=False))


def prepare(root, args):
    root.mkdir(parents=True, exist_ok=False)
    cache = root / '.rebuild-inputs'
    cache.mkdir()
    source = archive(PROOF['source'], args.source, cache, args.offline)
    extract(source, root, lambda _: True)
    inputs = PROOF['workspaceArchives']
    for name, record in inputs.items():
        cached = (args.api_archive if name == 'api-reference' else
                  args.archives / (name + '.tgz') if args.archives else None)
        path = archive(record, cached, cache, args.offline)
        if name == 'api-reference':
            # Default JS/style outputs precede the standalone job. Never restore its browser directory or late declaration outputs.
            include = lambda rel: rel.parts[:1] == ('dist',) and rel.parts[:2] != ('dist', 'browser') and not str(rel).endswith(('.d.ts', '.d.ts.map'))
        else:
            include = lambda rel: rel.parts[0] in ('dist', 'lib')
        extract(path, root / 'packages' / name, include)

    lock_path = root / 'pnpm-lock.yaml'
    workspace_path = root / 'pnpm-workspace.yaml'
    saved = {path: path.read_bytes() for path in (lock_path, workspace_path, root / 'package.json')}
    if digest(saved[lock_path]) != PROOF['lockfileSha256']:
        raise ValueError('Unexpected source lock')
    lock = list(yaml.safe_load_all(saved[lock_path]))[1]
    imp = lock['importers']
    selected = {'packages/' + name for name in inputs}
    installers = {'.': {}}
    for proj in sorted(selected):
        manifest = root / proj / 'package.json'
        saved[manifest] = manifest.read_bytes()
        data = json.loads(saved[manifest])
        dep = imp[proj].get('dependencies', {}).copy()
        wanted = set(data.get('peerDependencies', {}))
        if proj == API:
            wanted |= TOOLS
        for key in wanted:
            if key not in dep and key in imp[proj].get('devDependencies', {}):
                dep[key] = imp[proj]['devDependencies'][key]
        for key in ('dependencies', 'devDependencies', 'peerDependencies', 'peerDependenciesMeta', 'optionalDependencies', 'scripts'):
            data.pop(key, None)
        data['dependencies'] = {key: entry['specifier'] for key, entry in dep.items()}
        manifest.write_text(json.dumps(data))
        installers[proj] = {'dependencies': dep}
    trimmed = {key: lock[key] for key in ('lockfileVersion', 'settings', 'catalogs', 'overrides', 'packages', 'snapshots')}
    trimmed['importers'] = installers
    write_yaml(lock_path, trimmed)
    settings = yaml.safe_load(saved[workspace_path])
    settings.update(packages=sorted(selected), networkConcurrency=2, childConcurrency=1, minimumReleaseAge=0, maxSockets=2, fetchRetries=1)
    write_yaml(workspace_path, settings)
    (root / 'package.json').write_text(json.dumps({'name': 'scalar-standalone-evidence', 'version': '1.0.0', 'private': True, 'type': 'module', 'packageManager': 'pnpm@11.19.0'}))
    try:
        cmd = ['pnpm', 'install', '--frozen-lockfile', '--ignore-scripts', '--config.pm-on-fail=ignore', '--store-dir=' + str(args.store_dir.resolve() if args.store_dir else root / '.pnpm-repro-store'), '--package-import-method=hardlink']
        if args.offline:
            cmd.append('--offline')
        subprocess.run(cmd, cwd=root, check=True)
    finally:
        for path, contents in saved.items():
            path.write_bytes(contents)
    # CSS @import and @plugin are direct build-dependency edges, not JavaScript package imports.
    for proj in selected:
        package = root / proj
        manifest = json.loads((package / 'package.json').read_text())
        dependencies = manifest.get('dependencies', {}) | manifest.get('devDependencies', {})
        for name, directory in [('tailwindcss', 'tailwindcss@4.3.3'), ('@headlessui/tailwindcss', '@headlessui+tailwindcss@0.2.2_tailwindcss@4.3.3')]:
            link = package / 'node_modules' / name
            real = root / 'node_modules/.pnpm' / directory / 'node_modules' / name
            if name in dependencies and not link.exists():
                if not real.is_dir():
                    raise ValueError(f'Missing locked CSS tool {name}')
                link.parent.mkdir(parents=True, exist_ok=True)
                link.symlink_to(os.path.relpath(real, link.parent), target_is_directory=True)
    subprocess.run(['node', 'node_modules/vite/bin/vite.js', 'build', '-c', 'vite.standalone.config.ts'], cwd=root / API, check=True)


def verify(root):
    output = root / API / 'dist/browser'
    for name, expected in PROOF['outputs'].items():
        data = (output / name).read_bytes()
        if len(data) != expected['bytes'] or digest(data) != expected['sha256']:
            raise ValueError(f'{name} differs from the release')
    stats = json.loads((output / 'webpack-stats.json').read_bytes())
    stats.pop('builtAt')
    normalized = json.dumps(stats, sort_keys=True, ensure_ascii=False, separators=(',', ':')).encode()
    if digest(normalized) != PROOF['normalizedStatsSha256'] or normalized != gzip.decompress((HERE / 'webpack-stats.json.gz').read_bytes()):
        raise ValueError('Emitted module graph differs from the reviewed graph')
    print('Matched release UMD, source map and timestamp-independent emitted module graph.')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('workdir', type=Path, help='fresh workspace, or a completed build with --verify-only')
    parser.add_argument('--source', type=Path, help='cached immutable Scalar Git source archive')
    parser.add_argument('--archives', type=Path, help='directory of cached npm sibling archives named <workspace>.tgz')
    parser.add_argument('--api-archive', type=Path, help='cached @scalar/api-reference 1.77.0 npm archive')
    parser.add_argument('--store-dir', type=Path, help='existing pnpm store for a cached install')
    parser.add_argument('--offline', action='store_true', help='pass --offline to pnpm (requires a populated store)')
    parser.add_argument('--verify-only', action='store_true')
    options = parser.parse_args()
    project = options.workdir.resolve()
    if not options.verify_only:
        os.environ.update(NODE_OPTIONS='--max-old-space-size=1100', UV_THREADPOOL_SIZE='1', GOMAXPROCS='1', RAYON_NUM_THREADS='1', MALLOC_ARENA_MAX='2')
        if hasattr(os, 'sched_getaffinity'):
            os.sched_setaffinity(0, {max(os.sched_getaffinity(0))})
        prepare(project, options)
    verify(project)
