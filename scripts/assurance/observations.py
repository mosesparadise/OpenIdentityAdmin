"""Count observed test results from private, previously authenticated MTP reports."""
from collections import Counter
from itertools import islice
from pathlib import Path
import xml.etree.ElementTree as ET

from .reviews import require

NS = '{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}'
MAX_REPORTS = 256
MAX_BYTES = 32 * 1024 * 1024
MAX_TOTAL = 256 * 1024 * 1024
ZERO = 'failed error timeout aborted inconclusive passedButRunAborted notRunnable notExecuted disconnected warning completed inProgress pending'.split()


def one(element, name):
    children = element.findall(NS + name)
    require(len(children) == 1, 'missing or ambiguous report element')
    return children[0]


def read(path):
    require(path.is_file() and not path.is_symlink(), 'invalid report')
    with path.open('rb') as stream:
        data = stream.read(MAX_BYTES + 1)
    return parse(data), len(data)


def parse(data):
    require(len(data) <= MAX_BYTES and b'<!' not in data and b'\x00' not in data, 'unsupported report')
    root = ET.fromstring(data.decode('utf-8-sig'))
    require(root.tag == NS + 'TestRun' and root.get('id'), 'run identity')
    return root


def check_summary(root, count):
    summary = one(root, 'ResultSummary')
    require(count > 0 and summary.get('outcome') in ('Completed', 'Passed'), 'run status')
    expected = dict.fromkeys(ZERO, '0') | dict.fromkeys(('total', 'passed', 'executed'), str(count))
    require(one(summary, 'Counters').attrib == expected, 'inconsistent counters')
    require(not root.findall('.//{*}ErrorInfo') and
            all(x.get('outcome') in ('Completed', 'Passed') for x in root.findall('.//{*}RunInfo')), 'run error')


def binding(row):
    return row.attrib['testId'], row.attrib['executionId']


def results(root):
    """MTP theory display names can repeat. Bind on test and execution IDs, never name alone."""
    rows = list(one(root, 'Results'))
    check_summary(root, len(rows))
    require(all(row.tag == NS + 'UnitTestResult' and row.get('outcome') == 'Passed'
                and row.get('testName') for row in rows), 'invalid result')
    require(len(root.findall('.//{*}UnitTestResult')) == len(rows), 'unexpected result')
    for key in ('testId', 'executionId'):
        values = {row.get(key) for row in rows}
        require(all(values) and len(values) == len(rows), 'repeated result')
    by_id = {binding(row): row.attrib['testName'] for row in rows}
    entries = list(one(root, 'TestEntries'))
    require(all(row.tag == NS + 'TestEntry' for row in entries) and len(entries) == len(rows)
            and {binding(row) for row in entries} == by_id.keys(), 'entries differ')
    return by_id


def observe(root, methods):
    remaining = results(root)
    observed = []
    for definition in one(root, 'TestDefinitions'):
        key = definition.attrib['id'], one(definition, 'Execution').attrib['id']
        require(definition.tag == NS + 'UnitTest' and key in remaining, 'unknown definition')
        name = remaining.pop(key)
        require(name == definition.get('name'), 'definition mismatch')
        target = name.partition('(')[0]
        if target in methods:
            method = one(definition, 'TestMethod')
            require(method.attrib['className'] + '.' + method.attrib['name'] == target and
                    Path(method.attrib['codeBase']).name == methods[target] + '.dll', 'wrong method or assembly')
            observed.append((target, name))
    require(not remaining, 'incomplete definitions')
    return observed


def summarize(pairs, methods, expected):
    counts = Counter(key for key, _ in pairs)
    require(counts.keys() == methods.keys(), 'missing method')
    reviewed = Counter(name for key, name in pairs if key in expected)
    require(reviewed.keys() == set().union(*expected.values()), 'reviewed case mismatch')
    return {'observed_methods': len(counts), 'observed_results': len(pairs),
            'reviewed_provider_cases': len(reviewed), 'repeated_provider_results': sum(reviewed.values()) - len(reviewed),
            'by_method': dict(counts)}


def collect(folder, methods, expected):
    """Require all referenced methods and all cases in reviewed provider inventories."""
    require(folder.is_dir() and not folder.is_symlink(), 'report folder')
    paths = list(islice(folder.iterdir(), MAX_REPORTS + 1))
    require(0 < len(paths) <= MAX_REPORTS and all(p.suffix == '.trx' for p in paths), 'report inventory')
    seen, executions, pairs, total = set(), set(), [], 0
    for path in paths:
        root, size = read(path)
        total += size
        require(total <= MAX_TOTAL and root.get('id') not in seen, 'report set')
        seen.add(root.get('id'))
        pairs.extend(observe(root, methods))
        current = {row.attrib['executionId'] for row in one(root, 'Results')}
        require(executions.isdisjoint(current), 'repeated execution')
        executions.update(current)
    return {'reports': len(seen), **summarize(pairs, methods, expected)}
