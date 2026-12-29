"""Reconcile the published .NET runtime graphs with committed locks and verified file bytes."""
import base64
from graphlib import TopologicalSorter
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import re
import subprocess
from tempfile import TemporaryDirectory
import zipfile

from . import contents, manifest, publish
from .contents import HOSTS, TARGET, require, unique

BINARY = {'.dll', '.so', '.dylib'}
ASSET_GROUPS = ('runtime', 'resources', 'runtimeTargets', 'native')


def lock_path(role, assembly):
    family = 'migrations' if role == 'migrator' else 'backend'
    return f'src/{family}/{assembly}/packages.lock.json'


def indexed(lock):
    require(type(lock['version']) is int and lock['version'] in (1, 2))
    require(lock['dependencies'].keys() == {'net10.0'})
    return unique([(key.lower(), value) for key, value in lock['dependencies']['net10.0'].items()])


def identity(key):
    name, version = key.split('/')
    require(re.fullmatch(r'[A-Za-z0-9_.-]+', name))
    require(re.fullmatch(r'[0-9]+(?:\.[0-9]+){1,3}(?:-[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?', version))
    return name, version


def library(key, description, locked, assembly):
    name, version = identity(key)
    entry = locked.get(name.lower())
    if description['type'] == 'project':
        require(description['sha512'] == '')
        if name == assembly:
            require(entry is None)
        else:
            require(entry is not None and entry['type'] == 'Project')
        return {'kind': 'project'}
    require(name != assembly and description['type'] == 'package')
    require(entry is not None and entry['type'] in ('Direct', 'Transitive', 'CentralTransitive'))
    require(entry['resolved'] == version and description['sha512'] == 'sha512-' + entry['contentHash'])
    digest = base64.b64decode(entry['contentHash'], validate=True)
    require(len(digest) == 64 and base64.b64encode(digest).decode() == entry['contentHash'])
    return {'kind': 'nuget', 'nugetContentHash': digest.hex()}


def asset_path(group, path, metadata):
    relative = PurePosixPath(path)
    require(not relative.is_absolute() and '..' not in relative.parts and '\\' not in path)
    require(relative.as_posix() == path and relative.suffix in BINARY)
    if group == 'resources':
        locale = metadata['locale']
        require(re.fullmatch('[a-zA-Z0-9-]+', locale))
        return locale + '/' + relative.name
    return path if group == 'runtimeTargets' else relative.name


def paths(node):
    require(node.keys() <= {*ASSET_GROUPS, 'dependencies'})
    for group in ASSET_GROUPS:
        for path, metadata in node.get(group, {}).items():
            yield path, asset_path(group, path, metadata)


def payloads(node, files, claimed):
    result = {}
    for _, name in paths(node):
        require(name in files and name not in claimed)
        claimed.add(name)
        result[name] = files[name]
    require(result)
    return result


def archive(key, node, component, target, cache):
    """Compare exact published bytes with entries from the locked restore. Never extract."""
    name, version = identity(key.lower())
    require(name not in ('.', '..'))
    directory = cache / name / version
    file = directory / (name + '.' + version + '.nupkg')
    metadata = contents.read(directory / '.nupkg.metadata')
    require(base64.b64decode(metadata['contentHash'], validate=True).hex() == component['nugetContentHash'])
    with file.open('rb') as stream:
        sha = hashlib.file_digest(stream, 'sha512')
        expected = Path(str(file) + '.sha512').read_text().strip()
        require(base64.b64encode(sha.digest()).decode() == expected)
        stream.seek(0)
        with zipfile.ZipFile(stream) as package:
            require(len(package.namelist()) == len(set(package.namelist())))
            for source, published in paths(node):
                info = package.getinfo(source)
                require(info.file_size == (target / published).stat().st_size)
                with package.open(info) as entry:
                    require(hashlib.file_digest(entry, 'sha256').hexdigest() == component['files'][published])
    return sha.hexdigest()


def edges_match(key, edges, names, locked, assembly):
    name = identity(key)[0]
    actual = {identity(edge)[0].lower() for edge in edges}
    if name == assembly:
        require(all(locked[edge]['type'] in ('Project', 'Direct') for edge in actual))
    else:
        children = locked[name.lower()].get('dependencies', {})
        require(isinstance(children, dict))
        require(actual == {n.lower() for n in children} & names.keys())


def connected(components, root):
    remaining, seen = [root], set()
    while remaining:
        key = remaining.pop()
        if key not in seen:
            require(key in components)
            seen.add(key)
            remaining.extend(components[key]['dependsOn'])
    require(seen == components.keys())
    TopologicalSorter({k: v['dependsOn'] for k, v in components.items()}).prepare()


def graph(deps, lock, assembly, files):
    require(deps['runtimeTarget']['name'] == TARGET and deps['targets'].keys() == {TARGET})
    nodes, libraries = deps['targets'][TARGET], deps['libraries']
    require(nodes.keys() == libraries.keys())
    names = unique([(identity(key)[0].lower(), key) for key in nodes])
    locked = indexed(lock)
    claimed, components = set(), {}
    for key, node in nodes.items():
        component = library(key, libraries[key], locked, assembly)
        edges = [name + '/' + version for name, version in node.get('dependencies', {}).items()]
        edges_match(key, edges, names, locked, assembly)
        component['dependsOn'] = sorted(edges)
        component['files'] = payloads(node, files, claimed)
        if component['kind'] == 'project':
            require(identity(key)[0] + '.dll' in component['files'])
        components[key] = component
    require(claimed == files.keys())
    root = names[assembly.lower()]
    connected(components, root)
    return {'root': root, 'components': components}


def verified_inventory(directory, revision, digest, cache):
    manifest.verify(directory, revision, digest)
    hosts, packages = {}, {}
    with TemporaryDirectory() as temp:
        source = Path(temp)
        publish.snapshot(source, revision)
        contents.validate(source, directory, HOSTS, published=True)
        for role, assembly in HOSTS.items():
            target = directory / role
            files = {p.relative_to(target).as_posix(): manifest.file_digest(p)
                     for p in target.rglob('*') if p.is_file() and p.suffix in BINARY}
            deps = contents.read(target / (assembly + '.deps.json'))
            lock = contents.read(source / lock_path(role, assembly))
            hosts[role] = graph(deps, lock, assembly, files)
            for key, value in hosts[role]['components'].items():
                if value['kind'] == 'nuget':
                    node = deps['targets'][TARGET][key]
                    value['archiveSha512'] = archive(key, node, value, target, cache)
                    hashes = (value['nugetContentHash'], value['archiveSha512'])
                    require(packages.setdefault(key.lower(), hashes) == hashes)
    manifest.verify(directory, revision, digest)
    return {'schema': 1, 'revision': revision, 'release': digest, 'hosts': hosts}


def inventory(directory, revision, digest):
    try:
        cache = Path(os.environ.get('NUGET_PACKAGES', str(Path.home() / '.nuget/packages')))
        return verified_inventory(directory, revision, digest, cache)
    except (ValueError, TypeError, LookupError, OSError, AttributeError, RuntimeError, zipfile.BadZipFile,
            subprocess.SubprocessError, OverflowError):
        raise ValueError('Managed release inventory failed') from None


def encode(data):
    return (json.dumps(data, sort_keys=True, separators=(',', ':')) + '\n').encode()


def write(path, data):
    """Create an owner-only sidecar without replacing a previous report."""
    encoded = encode(data)
    try:
        with os.fdopen(os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600), 'wb') as stream:
            stream.write(encoded)
    except OSError:
        raise ValueError('Private release report unavailable') from None
    return hashlib.sha256(encoded).hexdigest()
