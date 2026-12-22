#!/usr/bin/env python3
"""Rebuild the fixed Scalar assembly from a verified scalar177-reproduction workspace."""
import argparse
from collections import Counter
import gzip
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import zipfile

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / 'scalar177-reproduction'))
import rebuild as upstream

PACKAGE = 'IdentityPlatform.Vendor.Scalar.2.19.0-identityplatform.1.nupkg'
PINS = {
    'parse5': ('8.1.1', 'd5de6c6b89fb1bd6574cb236d19a19f6635a6630e41f127a88b72c177f6ca321'),
    'entities': ('9.0.0', 'f93f36ae30dbc07243b5ca8e060dee3713fc60968a9475715606c54fa48b48d9')
}
GENERATOR = {
    'url': 'https://api.nuget.org/v3-flatcontainer/netescapades.enumgenerators.generators/1.0.0-beta21/netescapades.enumgenerators.generators.1.0.0-beta21.nupkg',
    'sha256': 'b6d4bde1e72ce31809c7b9ccc55e347d9fc3bb025109be086c386fe5f8f5b13f'
}


def use_fixed_parser(root, offline):
    store = root / 'node_modules/.pnpm'
    installed = {}
    for name, (version, sha) in PINS.items():
        url = f'https://registry.npmjs.org/{name}/-/{name}-{version}.tgz'
        archive = upstream.archive({'url': url, 'sha256': sha}, None, root / '.rebuild-inputs', offline)
        path = store / f'{name}@{version}' / 'node_modules' / name
        path.mkdir(parents=True, exist_ok=False)
        upstream.extract(archive, path, lambda _: True)
        installed[name] = path
    link = installed['parse5'].parent / 'entities'
    link.symlink_to(os.path.relpath(installed['entities'], link.parent), target_is_directory=True)
    for consumer in ['hast-util-from-html@2.0.3', 'hast-util-raw@9.0.3']:
        link = store / consumer / 'node_modules/parse5'
        if not link.is_symlink() or link.resolve() != store / 'parse5@7.3.0/node_modules/parse5':
            raise ValueError(f'Unexpected parser input for {consumer}')
        link.unlink()
        link.symlink_to(os.path.relpath(installed['parse5'], link.parent), target_is_directory=True)
    subprocess.run(['node', 'node_modules/vite/bin/vite.js', 'build', '-c', 'vite.standalone.config.ts'],
                   check=True, cwd=root / upstream.API)


def sources(folder):
    data = json.loads((folder / 'standalone.js.map').read_bytes())
    return list(zip(data['sources'], data['sourcesContent'], strict=True))


def verify_sources(folder, baseline):
    def unchanged(entries):
        return Counter((name, content) for name, content in entries if not any(f'/{pkg}@' in name for pkg in PINS))

    fixed = sources(folder)
    if unchanged(baseline) != unchanged(fixed):
        raise ValueError('Unrelated mapped sources changed')
    for pkg, (version, _) in PINS.items():
        prefix = f'../../../../node_modules/.pnpm/{pkg}@{version}/node_modules/{pkg}/'
        files = [(name, content) for name, content in fixed if f'/{pkg}@' in name]
        if not files or any(not name.startswith(prefix) or '..' in name[len(prefix):].split('/')
                            or (folder / name).read_bytes() != content.encode() for name, content in files):
            raise ValueError(f'Unexpected mapped {pkg} source')


def package(root, dest, offline, source):
    generator = upstream.archive(GENERATOR, None, root / '.rebuild-inputs', offline)
    (dest / 'tools').mkdir()
    shutil.copyfile(generator, dest / 'tools' / GENERATOR['url'].split('/')[-1])
    (dest / 'NuGet.Config').write_text('<configuration><packageSources><clear/><add key="tools" value="tools"/></packageSources></configuration>')
    (dest / 'global.json').write_text('{"sdk":{"version":"10.0.405","rollForward":"disable"}}')
    shutil.copyfile(HERE / 'Wrapper.csproj.in', dest / 'Wrapper.csproj')
    archive = upstream.archive(upstream.PROOF['source'], source, root / '.rebuild-inputs', offline)
    original = dest.parent / 'original'
    upstream.extract(archive, original, lambda p: str(p) == 'LICENSE' or p.parts[:2] == ('integrations', 'dotnet'))
    shutil.copyfile(original / 'LICENSE', dest / 'LICENSE')
    base = original / 'integrations/dotnet'
    wrapper = base / 'aspnetcore/src/Scalar.AspNetCore'
    for directory in (wrapper, base / 'shared/src/Scalar.Shared'):
        for source in sorted(directory.rglob('*.cs')):
            target = dest / directory.name / source.relative_to(directory)
            target.parent.mkdir(exist_ok=True, parents=True)
            shutil.copyfile(source, target)
    assets = dest / 'StaticAssets'
    assets.mkdir()
    for name in ('scalar.js', 'scalar.aspnetcore.js', 'favicon.svg'):
        source = root / upstream.API / 'dist/browser/standalone.js' if name == 'scalar.js' else wrapper / 'StaticAssets' / name
        (assets / (name + '.gz')).write_bytes(gzip.compress(source.read_bytes(), compresslevel=9, mtime=0))
    subprocess.run(['dotnet', 'pack', 'Wrapper.csproj', '-c', 'Release', '-o', 'out'], check=True, cwd=dest,
                   env={**os.environ, 'NUGET_PACKAGES': str(dest / 'cache')})
    with zipfile.ZipFile(dest / 'out' / PACKAGE) as packed, zipfile.ZipFile(dest / PACKAGE, 'w') as stable:
        for name in sorted(packed.namelist()):
            info = zipfile.ZipInfo(name)
            info.external_attr = 0o100644 << 16
            stable.writestr(info, packed.read(name))


def build(root, output, offline, source):
    upstream.verify(root)
    folder = root / upstream.API / 'dist/browser'
    baseline = sources(folder)
    use_fixed_parser(root, offline)
    verify_sources(folder, baseline)
    if not output:
        inventory = json.loads((HERE.parent / 'scalar219-parse5811-inventory.json').read_bytes())
        if upstream.digest((folder / 'standalone.js.map').read_bytes()) != inventory['proof']['standaloneMapSha256']:
            raise ValueError('Rebuilt source map differs from review')
    graph = json.loads((folder / 'webpack-stats.json').read_bytes())
    graph.pop('builtAt')
    normalized = json.dumps(graph, sort_keys=True, ensure_ascii=False, separators=(',', ':')).encode()
    with tempfile.TemporaryDirectory() as scratch:
        dest = Path(scratch) / 'package'
        dest.mkdir()
        package(root, dest, offline, source)
        if output:
            output.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(dest / PACKAGE, output / PACKAGE)
            (output / 'graph.json.gz').write_bytes(gzip.compress(normalized, mtime=0))
        elif (dest / PACKAGE).read_bytes() != (HERE / 'feed' / PACKAGE).read_bytes() or normalized != gzip.decompress((HERE / 'graph.json.gz').read_bytes()):
            raise ValueError('Rebuilt package or module graph differs from review')
        print(hashlib.sha256((dest / PACKAGE).read_bytes()).hexdigest(), PACKAGE)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('workspace', type=Path)
    parser.add_argument('--output', type=Path)
    parser.add_argument('--source', type=Path)
    parser.add_argument('--offline', action='store_true')
    args = parser.parse_args()
    os.environ.update(NODE_OPTIONS='--max-old-space-size=1100', UV_THREADPOOL_SIZE='1', GOMAXPROCS='1', RAYON_NUM_THREADS='1', MALLOC_ARENA_MAX='2')
    if hasattr(os, 'sched_getaffinity'):
        os.sched_setaffinity(0, {max(os.sched_getaffinity(0))})
    build(args.workspace.resolve(), args.output, args.offline, args.source)
