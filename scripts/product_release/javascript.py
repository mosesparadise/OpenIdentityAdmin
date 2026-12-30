"""Index reviewed npm inputs by installation path, including aliases and optional platforms."""
import base64
import hashlib
from pathlib import Path
import re
import subprocess
from tempfile import TemporaryDirectory

from . import contents, publish
from .contents import require

PROJECTS = {'ui': ('Ui', 'admin-ui'), 'contracts': ('Contracts', 'contracts')}
MODULE = 'node_modules/'
NAME = r'(?:@[a-z0-9][a-z0-9_.-]*/)?[a-z0-9][a-z0-9_.-]*'
LOCATION = re.compile(r'node_modules/' + NAME + r'(?:/node_modules/' + NAME + r')*')
KINDS = ('dependencies', 'optionalDependencies', 'peerDependencies')
TAILWIND = MODULE + 'tailwindcss'
VERSION = r'[0-9]+\.[0-9]+\.[0-9]+'
DIRECTIVES = (
    '@import "tailwindcss" source(none);',
    '@source "../../Features";',
    '@source "../../Components";',
    '@import "../../../IdentityPlatform.DesignTokens/tokens.css";',
)


def reference(location, name, packages):
    """Resolve the closest installed dependency starting at the requesting package."""
    require(re.fullmatch(NAME, name))
    while True:
        key = (location + '/' if location else '') + MODULE + name
        if key in packages:
            return key
        require(location)
        location = location.rpartition('/' + MODULE)[0]


def links(path, row, packages, aliases, overrides):
    groups = KINDS if path else (*KINDS, 'devDependencies')
    bundled = row.get('bundleDependencies', [])
    require(isinstance(bundled, list) and len(bundled) == len(set(bundled)))
    require(set(bundled) <= row.get('dependencies', {}).keys())
    edges = {}
    for group in groups:
        for name, requested in row.get(group, {}).items():
            require(re.fullmatch(NAME, name) and isinstance(requested, str) and requested)
            if name in bundled:
                continue
            target = reference(path, name, packages)
            requested = overrides.get((path, name), requested)
            actual = packages[target].get('name', name)
            if requested.startswith('npm:'):
                alias, _, requested = requested[4:].rpartition('@')
                require(alias == actual and requested.strip())
                aliases.add(target)
            if not path or re.fullmatch(VERSION, requested):
                require(packages[target]['version'] == requested)
            edges.setdefault(group, []).append(target)
    return {kind: sorted(names) for kind, names in edges.items()}


def component(path, row, review):
    require(LOCATION.fullmatch(path) and 'link' not in row)
    name = row.get('name', path.rsplit(MODULE, 1)[1])
    version = row['version']
    require(re.fullmatch(NAME, name) and re.fullmatch(VERSION, version))
    archive = name.split('/')[-1] + '-' + version + '.tgz'
    require(row['resolved'] == 'https://registry.npmjs.org/' + name + '/-/' + archive)
    require(row['license'] in review['allowedExpressions'])
    digest = base64.b64decode(row['integrity'].removeprefix('sha512-'), validate=True)
    require(len(digest) == 64 and 'sha512-' + base64.b64encode(digest).decode() == row['integrity'])
    for flag in ('optional', 'dev', 'devOptional'):
        require(type(row.get(flag, False)) is bool)
    platforms = {k: row[k] for k in ('os', 'cpu', 'libc') if k in row}
    for values in platforms.values():
        require(isinstance(values, list) and values and all(isinstance(v, str) and v for v in values))
    return {'name': name, 'version': version, 'license': row['license'], 'sha512': digest.hex(),
            'platforms': platforms, 'optional': row.get('optional', False), 'usage': 'toolchain'}


def reachable(edges, records):
    seen, pending = set(), [edges]
    while pending:
        for targets in pending.pop().values():
            for target in targets:
                if target not in seen:
                    seen.add(target)
                    pending.append(records[target]['links'])
    require(seen == records.keys())


def generator_overrides(manifest, compatibility):
    if compatibility is None:
        require('overrides' not in manifest)
        return {}
    generator, parser = 'openapi-typescript', '@redocly/openapi-core'
    overrides = {'.': compatibility['parserVersion'], 'minimatch': compatibility['matcherVersion'],
                 'js-yaml': compatibility['yamlVersion']}
    require(manifest['overrides'] == {generator: {parser: overrides}})
    parent = MODULE + generator
    parser_path = parent + '/' + MODULE + parser
    return {(parent, parser): overrides['.'], (parser_path, 'js-yaml'): overrides['js-yaml'],
            (parser_path, 'minimatch'): overrides['minimatch']}


def graph(manifest, lock, review, compatibility=None):
    require(lock['lockfileVersion'] == 3 and manifest['private'] is True)
    packages = lock['packages']
    for key in ('name', 'version'):
        require(lock[key] == manifest[key])
    root_fields = ('name', 'version', 'engines', 'dependencies', 'devDependencies')
    require(manifest.keys() <= {*root_fields, 'private', 'scripts', 'type', 'overrides'})
    require(packages[''] == {k: manifest[k] for k in root_fields if k in manifest})
    aliases = set()
    overrides = generator_overrides(manifest, compatibility)
    roots = links('', packages[''], packages, aliases, overrides)
    records = {}
    for path, row in packages.items():
        if not path:
            continue
        item = component(path, row, review)
        item['links'] = links(path, row, packages, aliases, overrides)
        item['bundledRanges'] = {n: row['dependencies'][n] for n in row.get('bundleDependencies', [])}
        records[path] = item
    require(records)
    for parent, name in overrides:
        require(name in packages[parent]['dependencies'])
    for path, item in records.items():
        require(item['name'] == path.rsplit(MODULE, 1)[1] or path in aliases)
    reachable(roots, records)
    return {'name': manifest['name'], 'version': manifest['version'], 'engines': manifest['engines'],
            'lockSha256': review['lockSha256'], 'links': roots, 'packages': records,
            'overrides': manifest.get('overrides', {})}


def check_styles(stylesheet, tokens):
    """Only the reviewed Tailwind entry and local tokens supply stylesheet inputs."""
    require(tuple(stylesheet.splitlines()[:4]) == DIRECTIVES)
    extra = '\n'.join(stylesheet.splitlines()[4:]) + '\n' + tokens
    require(not re.search(r'@(?:import|source|plugin|config|reference)|url\s*\(', extra, re.I))


def shipped(project, inputs, notices):
    records = project['packages']
    require(isinstance(inputs, list) and inputs and inputs == sorted(set(inputs)))
    for path in inputs:
        require('\\' not in path and all(part not in ('', '.', '..') for part in path.split('/')))
        prefix, sep, leaf = path.rpartition(MODULE)
        require(sep)
        parts = leaf.split('/')
        length = 2 if leaf.startswith('@') else 1
        key = prefix + MODULE + '/'.join(parts[:length])
        require(len(parts) > length and key in records)
        records[key]['usage'] = 'browser-script'
    require(TAILWIND in project['links']['devDependencies'])
    require(records[TAILWIND]['usage'] == 'toolchain')
    records[TAILWIND]['usage'] = 'browser-css'
    headers = notices.splitlines()
    for row in records.values():
        if row['usage'] != 'toolchain':
            require(headers.count(f"{row['name']}@{row['version']} — {row['license']}") == 1)


def consistency(projects):
    identities = {}
    for project in projects.values():
        for row in project['packages'].values():
            key = row['name'], row['version']
            expected = row['sha512'], row['license']
            require(identities.setdefault(key, expected) == expected)


def collect(source):
    result = {}
    for key, (suffix, policy) in PROJECTS.items():
        folder = source / 'src/frontend' / ('IdentityPlatform.Admin.' + suffix)
        lock = folder / 'package-lock.json'
        review = contents.read(source / 'eng' / policy / 'npm-review.json')
        require(hashlib.sha256(lock.read_bytes()).hexdigest() == review['lockSha256'])
        compatibility = source / 'eng/contracts/generator-compatibility.json'
        result[key] = graph(contents.read(folder / 'package.json'), contents.read(lock), review,
                            contents.read(compatibility) if key == 'contracts' else None)
        if key == 'ui':
            check_styles((folder / 'Features/Shell/app.css').read_text(),
                         (folder.parent / 'IdentityPlatform.DesignTokens/tokens.css').read_text())
            shipped(result[key], contents.read(folder / 'tooling/bundle-inputs.json'),
                    (folder / 'generated/notices.txt').read_text())
    consistency(result)
    return result


def inventory(revision):
    require(re.fullmatch('[a-f0-9]{40}', revision))
    try:
        with TemporaryDirectory() as folder:
            inputs = ('src/frontend', 'eng/contracts/npm-review.json', 'eng/admin-ui/npm-review.json',
                      'eng/contracts/generator-compatibility.json')
            publish.snapshot(Path(folder), revision, inputs)
            return {'schema': 1, 'revision': revision, 'projects': collect(Path(folder))}
    except (ValueError, TypeError, LookupError, OSError, AttributeError, RuntimeError, subprocess.SubprocessError):
        raise ValueError('JavaScript release inventory failed') from None
