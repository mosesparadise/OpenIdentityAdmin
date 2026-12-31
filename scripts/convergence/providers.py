"""Reconcile approved provider inventories and representative requirement links."""
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import re
import sys
from xml.etree import ElementTree

from . import requirements

if __package__ == 'convergence':
    from assurance import traceability
else:
    from ..assurance import traceability

native = traceability.native
require = requirements.require
TABLE = '| Requirement | Review focus | Source | Native method | Pairs |'
REVIEW = requirements.MATRIX.with_name('providers.md')
SQL_GUARD = 'IdentityPlatform.Administrator.Tests.Features.Governance.Failures.SqlPrivilegeGuardTests.'
GUARD_DIGEST = '420e114c2db3b56e6073acee8c6b295f13bbc925f830c9e1bbe3ab732de47381'
ARGUMENT = re.compile(r'\((provider|name): ("?)(PostgreSql|SqlServer)\2(?:, \w+: [^()\r\n]+)?\)')
ROW = re.compile(r'\| (\S+) \| ([^|]+) \| \[(\w+)\]\(\.\./\.\./(tests/[^()]+\.cs)\) \| `(\w+)` \| ([1-9][0-9]*) \|')


def counterparts(project, inventory):
    """Replace only the leading provider argument. Preserve all other coordinates."""
    by_provider = {}
    specific = {}
    for provider in native.PROVIDERS:
        indexed = by_provider[provider] = {}
        for name in inventory[provider]:
            meta = inventory['metadata'][name]
            method = name.partition('(')[0]
            traceability.check_native_type(meta, project, method)
            if provider == 'SqlServer' and method.startswith(SQL_GUARD):
                specific[name] = meta
                continue
            match = ARGUMENT.fullmatch(name, len(method))
            require(match and match[3] == provider, 'missing or mismatched provider argument')
            key = name[:match.start(3)] + '<provider>' + name[match.end(3):]
            traits = [trait for trait in meta['traits'] if trait['key'] != 'Provider']
            require(key not in indexed, 'ambiguous provider pair')
            indexed[key] = name, native.metadata_identity(dict(meta, traits=traits))
    postgres, sql = (by_provider[key] for key in native.PROVIDERS)
    require(postgres.keys() == sql.keys(), 'unpaired provider case')
    pairs = {}
    for key, (name, identity) in postgres.items():
        require(identity == sql[key][1], 'provider signatures or traits differ')
        pairs[name] = sql[key][0]
    return pairs, specific


def inventories(root):
    pairs, specific = {}, {}
    methods = defaultdict(list)
    for project, filename in traceability.MATRICES.items():
        data = native.load_inventory(root / 'eng' / filename)
        matched, unique = counterparts(project, data)
        require(pairs.keys().isdisjoint(matched) and specific.keys().isdisjoint(unique), 'duplicate native name')
        pairs.update(matched)
        for name in matched:
            methods[project, name.partition('(')[0]].append(name)
        specific.update(unique)
    encoded = json.dumps(specific, sort_keys=True, separators=(',', ':')).encode()
    require(sha256(encoded).hexdigest() == GUARD_DIGEST, 'SQL guard inventory changed')
    return pairs, specific, dict(methods)


def bindings(root, methods, expected, text):
    projects = [node.get('Path') for node in ElementTree.parse(root / 'IdentityPlatform.slnx').findall('.//Project')]
    require(text.count(TABLE) == 1, 'provider review header')
    lines = text.split(TABLE)[1].strip().splitlines()
    require(lines and lines[0] == '| --- | --- | --- | --- | --- |', 'provider review columns')
    links = defaultdict(dict)
    for line in lines[1:]:
        row = ROW.fullmatch(line)
        require(row, 'provider binding syntax')
        key, focus, label, source, method, count = row.groups()
        require(key in expected and focus.strip() and label == Path(source).stem, 'provider review scope')
        reference = source + '#' + method
        symbol, project = traceability.method_id(root, reference, projects)
        require(project in traceability.MATRICES and symbol not in links[key], 'duplicate or unrelated method')
        cases = methods.get((project, symbol), [])
        require(len(cases) == int(count), 'reviewed provider cases changed')
        links[key][symbol] = {'source': reference, 'focus': focus, 'pairs': sorted(cases)}
    require(links, 'empty provider selection')
    return dict(links)


def report(root=requirements.register.ROOT):
    expected = {row.id for row in requirements.matrix(root) if row.scope in ('Both', 'Browser')}
    pairs, specific, methods = inventories(root)
    links = bindings(root, methods, expected, (root / REVIEW).read_text(encoding='utf-8'))
    selected = {name for entries in links.values() for entry in entries.values() for name in entry['pairs']}
    return {'pairs': pairs, 'sql_guard_cases': sorted(specific), 'bindings': links,
            'unmapped_requirements': sorted(expected - links.keys()), 'unmapped_pairs': sorted(pairs.keys() - selected),
            'observations': 0, 'release_approval': False}


def main():
    try:
        result = report()
    except (OSError, ValueError, ElementTree.ParseError) as error:
        print(f'Invalid provider review: {error}', file=sys.stderr)
        return 1
    print(json.dumps(result, sort_keys=True))
    return 0


if __name__ == '__main__':
    sys.exit(main())
