"""Reconcile internal review notes with the official catalogue and named C# regressions."""
from collections import Counter
from dataclasses import dataclass
from pathlib import Path
import re
import sys

from .worklist import register

TASKS = Path('specs/079-assurance-evidence/tasks.md')
NOTES = Path('docs/assurance/reviews')
CHAPTERS = {
    'T003': (1, 2), 'T004': (3,), 'T005': (4, 5), 'T006': (6,), 'T007': (7,), 'T008': (8,),
    'T009': (9,), 'T010': (10,), 'T011': (11, 12), 'T012': (13, 14), 'T013': (15, 16, 17),
}
MANUAL = 'manual'
EXTERNAL = 'external'
METHOD = r'Given_\w+_When_\w+_Then_\w+'
require = register.require


@dataclass(frozen=True)
class Procedure:
    control: str
    section: str
    source: str
    regression: str
    check: str
    outstanding: str


def selected(root):
    lines = (root / TASKS).read_text(encoding='utf-8')
    tasks = re.findall(r'^- \[([x ])\] (T\d{3}) .+', lines, re.MULTILINE)
    require([key for _, key in tasks] == [f'T{n:03}' for n in range(1, 21)], 'task inventory')
    require(re.fullmatch('x* *', ''.join(state for state, _ in tasks)), 'task order')
    expected = [key for state, key in tasks if key in CHAPTERS and state == 'x']
    folder = root / NOTES
    require(not folder.is_symlink(), 'review folder')
    actual = sorted(path.name for path in folder.iterdir()) if folder.exists() else []
    require(actual == [key + '.md' for key in expected], 'review inventory')
    return expected


def checked_path(root, prefix, value):
    path = Path(value)
    require(len(path.parts) > 1 and path.as_posix() == value and path.parts[0] == prefix, 'reference root')
    resolved = register.local_file(root, value, 'reference')
    require(resolved == root / value, 'indirect reference')
    return resolved


def check_regression(root, reference):
    location, separator, method = reference.partition('#')
    require(separator and location.endswith('.cs') and re.fullmatch(METHOD, method), 'regression name')
    code = checked_path(root, 'tests', location).read_text(encoding='utf-8')
    # Only accept simple xUnit source references. Leave ambiguous files for manual review.
    require('/*' not in code and not re.search(r'^\s*#\s*if\b', code, re.MULTILINE), 'ambiguous source')
    require('@"' not in code and '@$"' not in code
            and not re.search(r'"{3,}[ \t]*$', code, re.MULTILINE), 'ambiguous literals')
    pattern = (r'^\s*\[(?:Fact|Theory)\b[^\n]*\]\s*'
               r'(?:\[[^\n]*\]\s*)*public\s+(?:async\s+)?(?:Task|void)\s+' + method + r'\s*\(')
    matches = re.findall(pattern, code, re.MULTILINE)
    require(len(matches) == 1 and not re.search(r'\b(?:Skip\w*|Explicit)\s*=', matches[0]), 'regression declaration')


def evidence(root, line):
    match = re.fullmatch(r'- ([A-Z][A-Za-z0-9]+) · `([^`]+)` · `([^`]+)`', line)
    require(match, 'evidence format')
    name, source, regression = match.groups()
    checked_path(root, 'src', source)
    if regression != MANUAL:
        check_regression(root, regression)
    return name, (source, regression)


def parse(root, key, catalogue):
    path = checked_path(root, 'docs', str(NOTES / (key + '.md')))
    lines = iter(line for line in path.read_text(encoding='utf-8').splitlines() if line.strip())
    require(next(lines, '').startswith('# ' + key + ' · '), 'title')
    require(next(lines, '') == '## Evidence', 'evidence heading')
    references = {EXTERNAL: ('', MANUAL)}
    used = set()
    section = None
    procedures = []
    for line in lines:
        if section is None and line.startswith('- '):
            name, pair = evidence(root, line)
            require(name not in references and pair not in references.values(), 'duplicate reference')
            references[name] = pair
            continue
        require(len(procedures) < len(catalogue), 'unexpected procedure')
        row = catalogue[len(procedures)]
        if section != row['section_id']:
            section = row['section_id']
            require(line == f"## {section} · {row['section_name']}", 'section mismatch')
            continue
        control = 'v5.0.0-' + row['req_id'][1:]
        cells = line.split(' · ')
        require(len(cells) == 4 and cells[0] == f'- `{control}`', 'control order')
        name, check, outstanding = cells[1:]
        require(name in references, 'unknown evidence')
        require(all(len(text.strip()) >= 15 for text in (check, outstanding)), 'review detail')
        require(name != EXTERNAL or outstanding.startswith('Scope '), 'external scope evidence')
        used.add(name)
        procedures.append(Procedure(control, section, *references[name], check, outstanding))
    require(len(procedures) == len(catalogue), 'missing procedure')
    require(used - {EXTERNAL}, 'no source references')
    require(references.keys() - used <= {EXTERNAL}, 'unused evidence')
    require(len({item.check for item in procedures}) == len(procedures), 'duplicate review step')
    return procedures


def inventory(root=register.ROOT):
    root = Path(root).resolve()
    _, official, _ = register.snapshot(root)
    return procedures(root, official)


def procedures(root, official):
    result = []
    for key in selected(root):
        chapters = {f'V{number}' for number in CHAPTERS[key]}
        catalogue = [row for row in official.values() if row['chapter_id'] in chapters]
        result.extend(parse(root, key, catalogue))
    return result


def main(root=register.ROOT):
    try:
        items = inventory(root)
    except (ValueError, TypeError, OSError, RuntimeError, LookupError):
        print('Cannot reconcile review notes with the catalogue and source.', file=sys.stderr)
        return 1
    methods = Counter(item.regression for item in items)
    print(f'{len(items)}/{register.PIN["row_count"]} procedures, '
          f'{len(items) - methods[MANUAL]} with candidate regressions. Execution and assessment separate.')
    return 0


if __name__ == '__main__':
    sys.exit(main())
