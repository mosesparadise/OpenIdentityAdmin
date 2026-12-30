"""Verify a patched bundle and its webpack source inputs against the reviewed inventory."""

import argparse
import base64
import gzip
import hashlib
import json
import tarfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
ORIGINAL = HERE.parent / 'swagger5341-reproduction'
RECEIPT = json.loads((HERE / 'build-receipt.json').read_text())
DEPENDENCIES = ('dompurify', 'js-yaml')


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def same(actual, expected, label):
    if actual != expected:
        raise ValueError(f'Unexpected {label}')


def walk_modules(items):
    for module in items:
        if module.get('filteredChildren') or module.get('filteredModules'):
            raise ValueError('Webpack omitted module records')
        if module.get('identifier'):
            yield module
        yield from walk_modules(module.get('children', []))
        yield from walk_modules(module.get('modules', []))


def emitted(build, asset, stats_path):
    stats = json.loads(stats_path.read_bytes())
    chunks = [chunk for chunk in stats['chunks'] if asset in chunk['files']]
    same(len(chunks), 1, f'chunk count for {asset}')
    modules = list(walk_modules(chunks[0]['modules']))
    ids = {module['identifier'] for module in modules}
    same(len(ids), len(modules), 'number of unique module identifiers')
    source = build / 'source'
    files = {}
    generated = set()
    for module in modules:
        if resource := module.get('nameForCondition'):
            path = Path(resource)
            files[path.relative_to(source).as_posix()] = digest(path)
        else:
            generated.add(module['identifier'].replace(str(source), '<source>'))
    return len(modules), files, generated


def compare_inputs(build, inventory, name, stats_path):
    asset = 'swagger-ui-bundle.js' if name == 'bundle' else 'swagger-ui.js'
    historical = inventory[f'swagger-{name}-component-inventory.json']
    expected = {item['path']: item['sha256'] for item in historical['firstPartyFiles']}
    for package in historical['packages']:
        for path, sha in package['modules'].items():
            expected[package['lockPath'] + '/' + path] = sha
    if name == 'bundle':
        for dependency in DEPENDENCIES:
            module = RECEIPT[dependency]['module']
            expected[f"node_modules/{dependency}/{module['path']}"] = module['sha256']
    count, files, generated = emitted(build, asset, stats_path)
    same(count, historical['emittedChunkModuleRecords'], 'emitted module count')
    same(files, expected, 'emitted file set or source file digest')
    same(generated, {item['identifier'].replace('/tmp/swagger-independent/source', '<source>')
                     for item in historical['generatedModules']}, 'generated modules')


def verify_dependency(build, dependency, archive):
    component = RECEIPT[dependency]
    integrity = 'sha512-' + base64.b64encode(hashlib.sha512(archive.read_bytes()).digest()).decode()
    same(integrity, component['integrity'], dependency + ' archive integrity')
    same(digest(archive), component['archiveSha256'], dependency + ' archive digest')
    for lock in ['package-lock.json', 'node_modules/.package-lock.json']:
        entry = json.loads((build / 'source' / lock).read_bytes())['packages']['node_modules/' + dependency]
        same((entry['version'], entry['integrity']), (component['version'], integrity), lock)
    module = component['module']
    with tarfile.open(archive, 'r:gz') as package:
        data = package.extractfile('package/' + module['path']).read()
    same(hashlib.sha256(data).hexdigest(), module['sha256'], dependency + ' archived module')


def verify(build, dompurify, yaml):
    inputs = RECEIPT['inputs']
    same(digest(HERE / 'dompurify.patch'), inputs['patchSha256'], 'dependency patch')
    same(digest(build / 'source/package-lock.json'), inputs['patchedLockSha256'], 'patched lock')
    same(digest(build / 'source/package.json'), inputs['patchedManifestSha256'], 'patched manifest')
    same(json.loads((build / 'rebuild-inputs.json').read_text())['node'], 'v' + inputs['node'], 'Node version')
    same(digest(HERE / 'yaml.patch'), inputs['yamlPatchSha256'], 'YAML patch')
    for name, archive in zip(DEPENDENCIES, (dompurify, yaml)):
        verify_dependency(build, name, archive)
    original = ORIGINAL / 'component-inventories.json.gz'
    same(digest(original), inputs['originalComponentInventoriesSha256'], 'reviewed inventory')
    inventory = json.loads(gzip.decompress(original.read_bytes()))
    compare_inputs(build, inventory, 'bundle', build / 'rebuilt-stats.json')
    compare_inputs(build, inventory, 'core', build / 'stats-core.json')
    for path, result in RECEIPT['outputs'].items():
        asset = build / path
        same((asset.stat().st_size, digest(asset)), (result['bytes'], result['sha256']), path)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('build', type=Path)
    parser.add_argument('dompurify_archive', type=Path)
    parser.add_argument('yaml_archive', type=Path)
    args = parser.parse_args()
    verify(args.build.resolve(), args.dompurify_archive.resolve(), args.yaml_archive.resolve())
    print('Verified the rebuilt assets, archive integrity and complete emitted input sets.')
