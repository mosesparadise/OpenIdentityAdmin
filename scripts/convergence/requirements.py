"""Reconcile the approved PRD and roadmap to the review matrix without inferring execution."""
from collections import Counter
from dataclasses import asdict, dataclass
import hashlib
import json
from pathlib import Path
import re
import sys

if __package__ == 'convergence':
    from assurance.worklist import PUBLIC_ROLES, register
else:
    from ..assurance.worklist import PUBLIC_ROLES, register

require = register.require
PRD = Path('docs/approved-v0.2/00-prd.md')
APPROVED = '186badbe4ea74f3b348845ff0a7d4037785f85901cc3a805412d35b82a020afe'
MATRIX = Path('specs/081-release-convergence/requirements.md')
IDS = [f'{kind}-{i:02}' for kind, last in (('FR', 25), ('NFR', 14)) for i in range(1, last + 1)]
LATER = 'FR-20'
SHARED = {'FR-22', 'FR-23'}
BROWSER = {f'FR-{i:02}' for i in (*range(1, 18), 19, 21)} | {'NFR-08', 'NFR-09', 'NFR-12', 'NFR-14'}
LINK = re.compile(r'\[([a-z]+|[0-9]{3})\]\(([^()\s]+)\)')
REFERENCES = {
    'later': PRD,
    'verification': Path('docs/approved-v0.2/05-verification-operations.md'),
    'quality': Path('docs/engineering/code-quality.md'),
    'evaluation': Path('docs/engineering/ai-evaluation.md'),
    'dataset': Path('specs/078-capacity-evidence/dataset.md'),
    'capacity': Path('specs/078-capacity-evidence/findings.md'),
}
TABLE = '| ID | Owner | Scope | Verify | Reject | Sources |'


@dataclass(frozen=True)
class Requirement:
    id: str
    title: str
    acceptance: str
    owner: str
    scope: str
    verify: str
    reject: str
    sources: tuple[str, ...]


def scope(key):
    if key == LATER:
        return 'Later'
    if key in SHARED:
        return 'Shared'
    return 'Browser' if key in BROWSER else 'Both'


def sources(root, value):
    paths = []
    for token in value.split(' '):
        match = LINK.fullmatch(token)
        require(match, 'source link')
        label, target = match.groups()
        if label.isdigit():
            filename = 'tasks.md' if label == '029' else 'verification.md'
            require(re.fullmatch(r'\.\./' + label + r'-[a-z0-9-]+/' + re.escape(filename), target),
                    'feature source')
            relative = 'specs/' + target[3:]
        else:
            require(label in REFERENCES, 'review source')
            relative = REFERENCES[label].as_posix()
            link = '../../' + relative if relative.startswith('docs/') else '../' + relative[6:]
            require(link == target, 'source path')
        expected = root / relative
        require(register.local_file(root, relative, 'matrix') == expected and expected.stat().st_size > 0,
                'missing review source')
        paths.append(relative)
    require(paths and len(set(paths)) == len(paths), 'source inventory')
    return tuple(paths)


def catalogue(root):
    text = (root / PRD).read_text(encoding='utf-8')
    require(hashlib.sha256(text.encode()).hexdigest() == APPROVED, 'review changed PRD')
    rows = re.findall(r'^\| (N?FR-\d+) \| (.+?) \| (.+?) \|$', text, re.M)
    require([key for key, _, _ in rows] == IDS, 'approved rows')
    roadmap = (root / 'docs/roadmap.md').read_text(encoding='utf-8')
    allocation = [line.strip() for line in roadmap.splitlines() if re.match(r'^\s*\|\s*N?FR-\d+', line)]
    require(len(allocation) == len(IDS), 'roadmap row count')
    for key, row in zip(IDS, allocation, strict=True):
        require(row.endswith('|'), 'roadmap columns')
        label, milestone, state = row[1:-1].split('|')
        name, description = label.split(maxsplit=1)
        require(name == key and description.strip() and milestone.strip() and state.strip(), 'roadmap allocation')
        excluded = ' '.join(state.split()).casefold() == 'outside r1'
        require(excluded == (key == LATER), 'roadmap boundary')
    return rows


def matrix(root=register.ROOT):
    root = root.resolve()
    text = (root / MATRIX).read_text(encoding='utf-8')
    require(text.count(TABLE) == 1, 'matrix header')
    lines = text.split(TABLE)[1].strip().splitlines()
    require(lines and lines[0] == '| --- | --- | --- | --- | --- | --- |', 'matrix columns')
    items = []
    for (key, title, acceptance), line in zip(catalogue(root), lines[1:], strict=True):
        require(line.startswith('| ') and line.endswith(' |') and line.count('|') == 7, 'matrix row')
        actual, owner, profile, verify, reject, links = line[2:-2].split(' | ')
        require(actual == key and owner in PUBLIC_ROLES and profile == scope(key), 'identity, owner or scope')
        verify, reject = ' '.join(verify.split()), ' '.join(reject.split())
        require(verify and reject and verify.casefold() != reject.casefold(), 'review criteria')
        items.append(Requirement(key, title, acceptance, owner, profile, verify, reject, sources(root, links)))
    return items


def report(root=register.ROOT):
    items = matrix(root)
    return {'requirements': [asdict(item) for item in items], 'scope': dict(Counter(i.scope for i in items)),
            'r1': [i.id for i in items if i.scope != 'Later'], 'observations': 0, 'release_approval': False}


def main():
    try:
        result = report()
    except (ValueError, OSError, RuntimeError) as error:
        print(f'Invalid requirement matrix: {error}', file=sys.stderr)
        return 1
    print(json.dumps(result, sort_keys=True))
    return 0


if __name__ == '__main__':
    sys.exit(main())
