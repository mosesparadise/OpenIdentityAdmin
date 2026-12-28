"""Reconcile the full catalogue, candidate methods and reviewed provider cases."""
from collections import Counter, defaultdict
import json
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET

from . import observations, reviews
from .reviews import register, require

if __package__ == 'assurance':
    import administrator_inventory as native
else:
    from .. import administrator_inventory as native

MATRICES = {
    'IdentityPlatform.Administrator.Tests': 'administrator-test-matrix.json',
    'IdentityPlatform.Persistence.Tests': 'persistence-test-matrix.json',
}


def method_id(root, reference, projects):
    source, method = reference.split('#')
    path = Path(source)
    require(len(path.parts) >= 4, 'missing project')
    project = path.parts[2]
    project_file = Path(*path.parts[:3]) / (project + '.csproj')
    require(projects.count(project_file.as_posix()) == 1, 'project outside solution')
    reviews.checked_path(root, 'tests', project_file.as_posix())
    code = reviews.checked_path(root, 'tests', source).read_text(encoding='utf-8')
    namespace = re.findall(r'^namespace ([A-Za-z0-9_.]+);', code, re.MULTILINE)
    # Restrict matching to the project's file-scoped, single test type convention.
    declaration = re.search(r'^    public (?:async )?(?:Task|void) ' + re.escape(method) + r'\(', code, re.M)
    require(declaration and len(namespace) == 1, 'test declaration')
    prefix = code[:declaration.start()]
    classes = re.findall(r'^public (?:sealed |partial |static )*class (\w+)', prefix, re.MULTILINE)
    require(classes == [path.stem] and not re.search(r'^}', prefix, re.M), 'ambiguous test class')
    nested = r'^[ \t]+(?:(?:public|private|internal|protected|sealed|partial|static|abstract|readonly) )*'
    require(not re.search(nested + r'(?:class|struct|record|interface) \w+[^\n;]*(?:\n|$)', prefix, re.M),
            'nested test type')
    return f'{namespace[0]}.{path.stem}.{method}', project


def indexed_methods(root, items):
    solution = ET.parse(root / 'IdentityPlatform.slnx')
    projects = [node.get('Path') for node in solution.findall('.//Project')]
    methods, controls = {}, {}
    for reference in sorted({item.regression for item in items} - {reviews.MANUAL}):
        key, project = method_id(root, reference, projects)
        require(key not in methods, 'duplicate method')
        methods[key] = project
        controls[key] = [item.control for item in items if item.regression == reference]
    require(methods, 'no candidate methods')
    return methods, controls


def check_native_type(record, project, key):
    signature = record['type']
    require(isinstance(signature, dict), 'native signature')
    assembly = signature.get('assemblyFullName')
    require(isinstance(assembly, str) and assembly.partition(',')[0] == project, 'native assembly')
    require([signature.get(field) for field in ('namespace', 'typeName', 'methodName')] == key.rsplit('.', 2),
            'native method')


def reviewed_cases(root, methods):
    cases = defaultdict(set)
    for project, filename in MATRICES.items():
        matrix = native.load_inventory(root / 'eng' / filename)
        wanted = {key for key, owner in methods.items() if owner == project}
        for provider in native.PROVIDERS:
            found = set()
            for name in matrix[provider]:
                key = name.partition('(')[0]
                if key in wanted:
                    check_native_type(matrix['metadata'][name], project, key)
                    found.add(key)
                    cases[key].add(name)
            require(found == wanted, 'missing native provider cases')
    return cases


def reconcile(items, official):
    require([item.control for item in items] == ['v5.0.0-' + sid[1:] for sid in official], 'control inventory')
    require([item.section for item in items] == [row['section_id'] for row in official.values()], 'section inventory')
    counts = defaultdict(Counter)
    for item in items:
        kind = 'candidate' if item.regression != reviews.MANUAL else 'manual' if item.source else 'external'
        counts[item.section.split('.')[0]][kind] += 1
    return {'by_chapter': dict(counts), 'procedures': dict(sum(counts.values(), Counter())),
            'controls': len(items), 'sections': len({item.section for item in items})}


def report(root=register.ROOT, folder=None):
    root = Path(root).resolve()
    rows, official, _ = register.snapshot(root)
    items = reviews.procedures(root, official)
    coverage = reconcile(items, official)
    methods, controls = indexed_methods(root, items)
    cases = reviewed_cases(root, methods)
    return {'format': 1, 'scope': 'candidate-references', **coverage,
            'pending': sum(row['applicability'] == 'pending' for row in rows),
            'unassessed': sum(row['result'] == 'not_assessed' for row in rows),
            'sources': len({item.source for item in items} - {''}),
            'methods': len(methods), 'projects': dict(Counter(methods.values())),
            'method_controls': controls, 'reviewed_provider_cases': sum(map(len, cases.values())),
            'observations': observations.collect(folder, methods, cases) if folder is not None else None}


def main(args):
    try:
        require(not args or len(args) == 2 and args[0] == '--trx' and args[1].strip(), 'arguments')
        result = report(folder=Path(args[1]) if args else None)
    except (ValueError, TypeError, OSError, RuntimeError, LookupError, ET.ParseError):
        print('Cannot reconcile ASVS references and test inventory.', file=sys.stderr)
        return 1
    print(json.dumps(result, sort_keys=True, indent=2))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
