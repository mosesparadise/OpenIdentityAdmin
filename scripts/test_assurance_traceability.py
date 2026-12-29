"""Exercise inventory and observation binding without publishing private test parameters."""
from contextlib import redirect_stderr, redirect_stdout
from io import StringIO
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch
from xml.etree import ElementTree as ET

from assurance import observations as obs, traceability as trace
from control_runner import run

ROOT = trace.register.ROOT
PROJECT = 'IdentityPlatform.Administrator.Tests'
CLASS = PROJECT + '.Features.ExampleTests'
METHOD = 'Given_Input_When_Verified_Then_Accept'
KEY = CLASS + '.' + METHOD
NAMES = [KEY + '(private-canary-' + provider + ')' for provider in trace.native.PROVIDERS]


def sample(names, run_id='run'):
    root = ET.Element(obs.NS + 'TestRun', id=run_id)
    summary = ET.SubElement(root, obs.NS + 'ResultSummary', outcome='Completed')
    counts = dict.fromkeys(('total', 'executed', 'passed'), str(len(names)))
    ET.SubElement(summary, obs.NS + 'Counters', **counts, **dict.fromkeys(obs.ZERO, '0'))
    results, entries, definitions = [ET.SubElement(root, obs.NS + tag)
                                     for tag in ('Results', 'TestEntries', 'TestDefinitions')]
    for i, name in enumerate(names):
        ids = {'testId': f'test{i}', 'executionId': f'execution{i}'}
        ET.SubElement(results, obs.NS + 'UnitTestResult', testName=name, outcome='Passed', **ids)
        ET.SubElement(entries, obs.NS + 'TestEntry', **ids)
        unit = ET.SubElement(definitions, obs.NS + 'UnitTest', name=name, id=ids['testId'])
        ET.SubElement(unit, obs.NS + 'Execution', id=ids['executionId'])
        ET.SubElement(unit, obs.NS + 'TestMethod', className=CLASS, name=METHOD, codeBase=PROJECT + '.dll')
    return root


SIGNATURE = {'assemblyFullName': PROJECT + ', Version=1.0.0.0', 'namespace': PROJECT + '.Features',
             'typeName': 'ExampleTests', 'methodName': METHOD}


class TraceabilityTests(unittest.TestCase):
    def setUp(self):
        work = tempfile.TemporaryDirectory()
        self.addCleanup(work.cleanup)
        self.root = Path(work.name)
        self.path = self.root / 'one.trx'

    def save(self, root):
        self.path.write_bytes(ET.tostring(root, encoding='utf-8'))

    def collect(self):
        return obs.collect(self.root, {KEY: PROJECT}, {KEY: set(NAMES)})

    def test_Given_CompleteReview_When_Reported_Then_OpenWorkAndMethodReuseRemainVisible(self):
        result = subprocess.run([sys.executable, '-m', 'scripts.assurance.traceability'],
                                cwd=ROOT, text=True, capture_output=True, timeout=30)
        self.assertEqual(0, result.returncode)
        report = json.loads(result.stdout)
        self.assertEqual({'candidate': 112, 'manual': 154, 'external': 79}, report['procedures'])
        self.assertEqual(17, len(report['by_chapter']))
        self.assertEqual(80, report['sections'])
        self.assertEqual(345, report['controls'])
        self.assertEqual(345, report['unassessed'])
        self.assertEqual(75, report['methods'])
        self.assertEqual(112, len({cid for ids in report['method_controls'].values() for cid in ids}))
        self.assertEqual(108, report['reviewed_provider_cases'])
        self.assertIsNone(report['observations'])

    def test_Given_MissingChapter_When_Reconciled_Then_RejectEvenIfTasksReopen(self):
        with patch.object(trace.reviews, 'procedures', return_value=[]), self.assertRaises(ValueError):
            trace.report()

    def test_Given_UnknownProjectOrClass_When_Indexed_Then_Reject(self):
        source = Path('tests/aspire') / PROJECT / 'ExampleTests.cs'
        reference = str(source) + '#' + METHOD
        with self.assertRaises(ValueError):
            trace.method_id(self.root, reference, [])
        project = source.with_name(PROJECT + '.csproj')
        (self.root / project.parent).mkdir(parents=True)
        (self.root / project).touch()
        (self.root / source).write_text(f'namespace {PROJECT};\npublic class OtherTests {{}}')
        with self.assertRaises(ValueError):
            trace.method_id(self.root, reference, [str(project)])

    def test_Given_DifferentEnclosingType_When_Indexed_Then_Reject(self):
        source = Path('tests/aspire') / PROJECT / 'ExampleTests.cs'
        project = source.with_name(PROJECT + '.csproj')
        (self.root / project.parent).mkdir(parents=True)
        (self.root / project).touch()
        prefix = f'namespace {PROJECT}.Features;\npublic sealed class ExampleTests\n{{\n'
        body = f'    [Fact]\n    public void {METHOD}() {{}}\n}}'
        args = (self.root, str(source) + '#' + METHOD, [str(project)])
        (self.root / source).write_text(prefix + body)
        self.assertEqual((KEY, PROJECT), trace.method_id(*args))
        for middle in ('}\ninternal class Other\n{\n', '    private sealed class Other\n    {\n'):
            (self.root / source).write_text(prefix + middle + body)
            with self.assertRaises(ValueError):
                trace.method_id(*args)

    def test_Given_MethodMissingOnOneProvider_When_Compared_Then_Reject(self):
        partial = dict(zip(trace.native.PROVIDERS, [[NAMES[0]], [NAMES[1].replace(KEY, KEY + 'Other')]]))
        partial['metadata'] = {NAMES[0]: {'type': SIGNATURE}}
        with patch.object(trace.native, 'load_inventory', return_value=partial), self.assertRaises(ValueError):
            trace.reviewed_cases(self.root, {KEY: PROJECT})

    def test_Given_StaleDisplayName_When_NativeTypeDiffers_Then_Reject(self):
        trace.check_native_type({'type': SIGNATURE}, PROJECT, KEY)
        for field in SIGNATURE:
            with self.assertRaises(ValueError):
                trace.check_native_type({'type': dict(SIGNATURE, **{field: 'Other'})}, PROJECT, KEY)

    def test_Given_PrivateTheoryNames_When_Observed_Then_ReturnOnlyPublicMethodCounts(self):
        self.save(sample(NAMES))
        result = self.collect()
        self.assertEqual({KEY: 2}, result['by_method'])
        self.assertEqual(2, result['reviewed_provider_cases'])
        self.assertNotIn('private-canary', json.dumps(result))

    def test_Given_RepeatedDisplayName_When_DistinctExecutions_Then_CountRowsWithoutInventingMethods(self):
        self.save(sample(NAMES + [NAMES[0]]))
        result = self.collect()
        self.assertEqual(1, result['repeated_provider_results'])
        self.assertEqual((1, 3, 2), (result['observed_methods'], result['observed_results'],
                                     result['reviewed_provider_cases']))

    def test_Given_IncompleteProviderOrUnrelatedMethod_When_Observed_Then_Reject(self):
        for names in ([], [NAMES[0]], [KEY + 'Other'], NAMES + [KEY + '(substitution)']):
            self.save(sample(names))
            with self.assertRaises(ValueError):
                self.collect()

    def test_Given_FailedOrContradictoryReport_When_Observed_Then_Reject(self):
        for tag, field, bad in [('UnitTestResult', 'outcome', 'Failed'), ('ResultSummary', 'outcome', 'Failed'),
                                ('Counters', 'failed', '1'), ('Counters', 'executed', '3'), ('Counters', 'notExecuted', '1')]:
            root = sample(NAMES)
            root.find('.//' + obs.NS + tag).set(field, bad)
            self.save(root)
            with self.assertRaises(ValueError):
                self.collect()

    def test_Given_SubstitutedTestIdentity_When_Observed_Then_Reject(self):
        for tag, field in [('TestEntry', 'executionId'), ('UnitTestResult', 'testName'), ('TestMethod', 'className'),
                           ('TestMethod', 'codeBase'), ('TestMethod', 'name'), ('UnitTest', 'id'), ('Execution', 'id')]:
            root = sample(NAMES)
            root.find('.//' + obs.NS + tag).set(field, 'other')
            self.save(root)
            with self.assertRaises(ValueError):
                self.collect()

    def test_Given_DuplicateExecutionIdentity_When_Observed_Then_Reject(self):
        for field in ('testId', 'executionId'):
            root = sample(NAMES)
            first, second = root.findall('.//' + obs.NS + 'UnitTestResult')
            second.set(field, first.get(field))
            self.save(root)
            with self.assertRaises(ValueError):
                self.collect()

    def test_Given_ReplayedReport_When_Collected_Then_Reject(self):
        self.save(sample(NAMES))
        (self.root / 'two.trx').write_bytes(self.path.read_bytes())
        with self.assertRaises(ValueError):
            self.collect()

    def test_Given_CopiedResults_When_RunIdChanges_Then_RejectExecutionReuse(self):
        self.save(sample(NAMES))
        (self.root / 'two.trx').write_bytes(ET.tostring(sample(NAMES, 'different')))
        with self.assertRaises(ValueError):
            self.collect()

    def test_Given_UnsafeOrMalformedReport_When_Collected_Then_RejectWithoutEcho(self):
        for content in ('<!DOCTYPE private-canary>', '<private-canary>'):
            self.path.write_text(content)
            out, err = StringIO(), StringIO()
            with redirect_stdout(out), redirect_stderr(err):
                self.assertEqual(1, trace.main(['--trx', str(self.root)]))
            self.assertEqual('', out.getvalue())
            self.assertNotIn('private-canary', err.getvalue())

    def test_Given_SymlinkOrOversizedReport_When_Collected_Then_Reject(self):
        self.save(sample(NAMES))
        with patch.object(obs, 'MAX_BYTES', 10), self.assertRaises(ValueError):
            self.collect()
        with tempfile.TemporaryDirectory() as outside:
            target = Path(outside) / 'external.trx'
            self.path.rename(target)
            self.path.symlink_to(target)
            with self.assertRaises(ValueError):
                self.collect()


if __name__ == '__main__':
    run(16)
