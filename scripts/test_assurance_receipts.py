"""Synthetic receipts for the private runner. No real suite access or identifiers."""
from contextlib import redirect_stdout
import hashlib
from io import StringIO
import json
import os
from pathlib import Path
import signal
import subprocess
import tempfile
import unittest
from unittest.mock import patch
from uuid import UUID
from xml.etree import ElementTree as ET

import config_op as op
from assurance import observations as obs
from control_runner import run
from test_assurance_traceability import sample

COMMIT, INVOCATION = 'a' * 40, 'b' * 32
TARGET = ('IdentityPlatform.Administrator.Tests.Features.ManagedApplications.ManagedInteroperabilityTests.'
          'Given_ManagedIssuer_When_Discovered_Then_OnlyEnabledCapabilitiesArePublished')
PROVIDERS = ('PostgreSql', 'SqlServer')


def snapshot(provider, kind):
    return json.dumps([provider, kind]).encode()


def runs():
    return {provider: dict(provider=provider, commit=COMMIT, invocation=INVOCATION,
                           testId=f'test{i}', planId=f'plan{i}', issuer='https://localhost:45501/',
                           informational=0, configuration='c'*64,
                           logDigest=hashlib.sha256(snapshot(provider, 'log')).hexdigest(),
                           infoDigest=hashlib.sha256(snapshot(provider, 'info')).hexdigest()) for i, provider in enumerate(PROVIDERS)}


def report(evidence):
    names = [TARGET + f'(provider: "{p}")' for p in PROVIDERS]
    root = sample(names, str(UUID(int=1)))
    for i, provider in enumerate(PROVIDERS):
        row = obs.one(root, 'Results')[i]
        execution = str(UUID(int=i + 2))
        row.set('executionId', execution)
        obs.one(root, 'TestEntries')[i].set('executionId', execution)
        unit = obs.one(root, 'TestDefinitions')[i]
        obs.one(unit, 'Execution').set('id', execution)
        obs.one(unit, 'TestMethod').attrib.update(className=TARGET.rsplit('.', 1)[0], name=TARGET.rsplit('.', 1)[1])
        raw = json.dumps(evidence[provider], sort_keys=True, separators=(',', ':')).encode()
        digest = hashlib.sha256(raw).hexdigest()
        output = ET.SubElement(row, obs.NS + 'Output')
        ET.SubElement(output, obs.NS + 'StdOut').text = f'IdentityConfigOp {provider} {COMMIT} {digest} 1.0.0 10.0.11 7.7.2'
    return ET.tostring(root)


def write(directory):
    records = runs()
    for provider, item in records.items():
        path = directory / (provider + '.json')
        path.touch(mode=0o600)
        path.write_text(op.canonical(item))
        for kind in ('info', 'log'):
            path = directory / f'{provider}.{kind}.json'
            path.touch(mode=0o600)
            path.write_bytes(snapshot(provider, kind))
    path = directory / 'discovery.trx'
    path.touch(mode=0o600)
    path.write_bytes(report(records))


class ReceiptTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.data = report(runs())

    def test_Given_PairedExecutions_When_Collected_Then_VerifyExactReport(self):
        write(self.root)
        receipt = op.receipts(self.root, COMMIT, INVOCATION, self.data)
        self.assertEqual(hashlib.sha256(self.data).hexdigest(), receipt['native']['sha256'])
        self.assertEqual({'PostgreSql': str(UUID(int=2)), 'SqlServer': str(UUID(int=3))},
                         receipt['native']['executions'])
        self.assertEqual(runs(), receipt['runs'])

    def test_Given_MissingOrReusedProviderReceipts_When_Loaded_Then_Reject(self):
        with self.assertRaises(FileNotFoundError):
            op.receipts(self.root, COMMIT, INVOCATION, self.data)
        for field in ('provider', 'testId', 'planId', 'infoDigest', 'logDigest'):
            records = runs()
            records['SqlServer'][field] = records['PostgreSql'][field]
            with self.assertRaises(ValueError):
                op.check_runs(records, COMMIT, INVOCATION)

    def test_Given_StaleOrMalformedReceipt_When_Read_Then_Reject(self):
        for field, value in [('configuration', 'f'*64), ('invocation', 'c'*32), ('commit', 'e'*40), ('issuer', 'wrong'),
                             ('informational', True), ('other', 1), ('testId', 'bad id')]:
            records = runs()
            records['SqlServer'][field] = value
            with self.assertRaises(ValueError):
                op.check_runs(records, COMMIT, INVOCATION)

    def test_Given_ReplayedReport_When_OnlyReceiptChanges_Then_Reject(self):
        for field, value in [('testId', 'replacement'), ('commit', 'f'*40), ('invocation', 'c'*32)]:
            records = runs()
            records['PostgreSql'][field] = value
            with self.assertRaises(ValueError):
                op.executions(self.data, records)

    def test_Given_InvalidReport_When_Binding_Then_Reject(self):
        for before, after in [(b'SqlServer', b'PostgreSql'), (b'IdentityConfigOp', b'Other'),
                              (b'IdentityConfigOp', b'IdentityConfigOp\nIdentityConfigOp'),
                              (b'Passed', b'Failed'), (COMMIT.encode(), b'other'), (b'Published', b'Other'),
                              (str(UUID(int=1)).encode(), b'canary'), (str(UUID(int=2)).encode(), b'canary'),
                              (str(UUID(int=3)).encode(), str(UUID(int=0)).encode())]:
            with self.subTest(before=before), self.assertRaises(ValueError):
                op.executions(self.data.replace(before, after), runs())

    def test_Given_ReversedMarkers_When_BothProvidersPassed_Then_Reject(self):
        root = ET.fromstring(self.data)
        first, second = root.findall('.//' + obs.NS + 'StdOut')
        first.text, second.text = second.text, first.text
        with self.assertRaises(ValueError):
            op.executions(ET.tostring(root), runs())

    def test_Given_MissingExportLocation_When_Executing_Then_StopBeforeContact(self):
        with patch.dict(os.environ, {}, clear=True), patch.object(op, 'check_container') as check, \
                self.assertRaises(KeyError):
            op.execute()
        check.assert_not_called()

    def test_Given_RevisionChangeDuringPlan_When_CallbackReturns_Then_WriteNothing(self):
        env = {op.RUN_DIRECTORY: str(self.root), op.CANDIDATE: COMMIT, op.INVOCATION: INVOCATION}
        with patch.dict(os.environ, env), patch.object(op, 'check_container'), \
                patch.object(op, 'candidate', side_effect=[COMMIT, 'f'*40]), \
                patch.object(op, 'run_plan', return_value={}), self.assertRaises(ValueError):
            op.record('SqlServer', 'https://localhost:45501/')
        self.assertEqual([], list(self.root.iterdir()))

    def simulate(self, folder, env):
        self.assertEqual(str(folder), env[op.RUN_DIRECTORY])
        self.assertEqual(COMMIT, env[op.CANDIDATE])
        self.assertEqual(INVOCATION, env[op.INVOCATION])
        write(folder)

    def exercise(self, final, output):
        with patch.dict(os.environ, {op.OUTPUT: str(output), op.CONFIGURATION: 'c'*64}), patch.object(op, 'check_container'), \
                patch.object(op.secrets, 'token_hex', return_value=INVOCATION), \
                patch.object(op, 'candidate', side_effect=[COMMIT, final]), \
                patch.object(op, 'run_native', side_effect=self.simulate):
            op.execute()

    def test_Given_ChangedCheckout_When_NativeRunEnds_Then_RejectBeforeExport(self):
        with self.assertRaises(ValueError):
            self.exercise('e' * 40, self.root / 'export')
        self.assertFalse((self.root / 'export').exists())

    def test_Given_ProtectedOutput_When_Exporting_Then_PreserveBytesAndSuppressIdentifiers(self):
        output = self.root / 'export'
        with redirect_stdout(StringIO()) as log:
            self.exercise(COMMIT, output)
        self.assertEqual('Private Config OP receipt and native report saved.\n', log.getvalue())
        self.assertEqual(self.data, (output / 'discovery.trx').read_bytes())
        self.assertEqual(runs(), json.loads((output / 'receipt.json').read_text())['runs'])
        with self.assertRaises(ValueError):
            self.exercise(COMMIT, output)

    def test_Given_Timeout_When_Terminating_Then_StopProcessGroup(self):
        with patch.object(op.subprocess, 'Popen') as start, patch.object(os, 'killpg') as stop, \
                patch.object(op.time, 'sleep'), self.assertRaises(subprocess.TimeoutExpired):
            process = start.return_value.__enter__.return_value
            process.pid = 42
            process.wait.side_effect = subprocess.TimeoutExpired('test', 900)
            op.run_native(self.root, {})
        self.assertTrue(start.call_args.kwargs['start_new_session'])
        self.assertEqual([(42, signal.SIGTERM), (42, signal.SIGKILL)], [c.args for c in stop.call_args_list])


if __name__ == '__main__':
    run(11)
