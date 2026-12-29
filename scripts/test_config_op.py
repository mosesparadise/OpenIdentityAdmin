"""Offline runner controls only. These synthetic responses are never conformance evidence."""
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch
import config_op as runner
from control_runner import run


class ConfigOpTests(unittest.TestCase):
    def setUp(self):
        self.issuer = 'https://localhost:45501/'
        self.server = {'discoveryUrl': self.issuer + '.well-known/openid-configuration'}
        self.module = 'oidcc-discovery-endpoint-verification'
        self.variant = {'server_metadata': 'discovery', 'client_registration': 'static_client'}
        self.plan = dict(name='oidcc-config-certification-test-plan', id='plan',
                         modules=[dict(testModule=self.module, variant=self.variant)])
        self.test = dict(id='test', name=self.module)
        self.info = dict(testId='test', planId='plan', testName=self.module, version='5.3.2',
                         config={'server': self.server}, variant=self.variant, status='FINISHED', result='PASSED')
        rows = [
            dict(src=self.module, startBlock=True),
            dict(src='GetDynamicServerConfiguration', result='SUCCESS', issuer=self.issuer,
                 code_challenge_methods_supported=['S256']),
            dict(src='EnsureDiscoveryEndpointResponseStatusCodeIs200', result='SUCCESS', http_status=200),
            dict(src='CheckDiscoveryEndpointReturnedJsonContentType', result='SUCCESS'),
            dict(src='CheckDiscEndpointDiscoveryUrl', result='SUCCESS', actual=self.server['discoveryUrl']),
            dict(src='CheckDiscEndpointIssuer', result='SUCCESS', issuer=self.issuer),
            dict(src='CheckDiscEndpointRegistrationEndpoint', result='INFO'),
            dict(src='FetchServerKeys', result='SUCCESS'),
            dict(src='OIDCCCheckDiscEndpointGrantTypesSupported', result='SUCCESS'),
            dict(src='CheckDiscEndpointAllEndpointsAreHttps', result='SUCCESS'),
            dict(src='EnsureServerConfigurationCodeChallengeMethodsSupportedIsAnArray', result='SUCCESS'),
            dict(src=self.module, result='FINISHED', testmodule_result='PASSED'),
            dict(src=self.module, msg='Tied entry'),
        ]
        self.logs = [dict(row, testId='test', _id=f'test-{i:032d}', time=min(i, len(rows) - 1))
                     for i, row in enumerate(rows, start=1)]
        self.calls = []

    def api(self, method, path, query=None, body=None):
        self.calls.append((method, path, query, body))
        return {'plan': self.plan, 'runner': self.test, 'info/test': self.info, 'log/test': self.logs}[path]

    def test_Given_PrivatePlan_When_Complete_Then_ReturnReceipt(self):
        result = runner.run_plan(self.issuer, self.api)
        self.assertEqual(result, dict(issuer=self.issuer, planId='plan', testId='test', informational=1))
        self.assertEqual(self.calls, [
            ('POST', 'plan', dict(planName=self.plan['name'], variant='{}'), {'server': self.server}),
            ('POST', 'runner', dict(test=self.module, plan='plan', variant=json.dumps(self.variant)), None),
            ('GET', 'info/test', None, None),
            ('GET', 'log/test', None, None)])

    def reject_log(self, rows):
        with self.assertRaises(ValueError):
            runner.check_log(rows, 'test', self.issuer)

    def test_Given_MissingEvidence_When_AnyRequiredConditionOrCompletionIsOmitted_Then_Reject(self):
        for index, row in enumerate(self.logs):
            if row.get('result') in ('SUCCESS', 'FINISHED'):
                with self.subTest(source=row['src']):
                    self.reject_log(self.logs[:index] + self.logs[index + 1:])
        for rows in ([], [{}], [None], [self.logs[1]], self.logs[-2:]):
            self.reject_log(rows)

    def test_Given_ContradictoryCondition_When_Complete_Then_Reject(self):
        for value in ('WARNING', 'FAILURE', 'SKIPPED', 'REVIEW', 'INTERRUPTED', 'PASSED', None, False):
            self.reject_log([dict(self.logs[0], result=value), *self.logs[1:]])
        for change in (dict(src='Other'), dict(result='INFO'), dict(issuer=self.issuer + 'other')):
            rows = self.logs.copy()
            rows[5] = dict(rows[5], **change)
            self.reject_log(rows)
        self.reject_log([*self.logs[:4], dict(self.logs[4], actual='other'), *self.logs[5:]])

    def test_Given_MisboundEvents_When_Reconciling_Then_Reject(self):
        for field, value in [('testId', 'other'), ('_id', 'bad'), ('_id', self.logs[0]['_id']),
                             ('time', True), ('time', -1), ('time', 50), ('src', '')]:
            with self.subTest(field=field):
                self.reject_log([*self.logs[:2], dict(self.logs[2], **{field: value}), *self.logs[3:]])

    def test_Given_ContradictoryTerminalRecord_When_ComparedWithInfo_Then_Reject(self):
        for key, value in [('testmodule_result', 'FAILED'), ('testmodule_result', None), ('src', 'other')]:
            self.reject_log([*self.logs[:-2], dict(self.logs[-2], **{key: value})])
        self.reject_log([*self.logs, dict(self.logs[-2], _id='test-' + 'a'*32, time=14)])
        self.reject_log([*self.logs[:-1], dict(self.logs[-1], time=14, result='SUCCESS')])
        self.reject_log([*self.logs[:-1], dict(self.logs[-1], testmodule_result='FAILED')])

    def test_Given_EqualTimestamps_When_EventsTieWithTerminal_Then_AllowTiesAndCountInfo(self):
        rows = [dict(row, time=1) for row in self.logs]
        rows[-2], rows[-3] = rows[-3], rows[-2]
        self.assertEqual(1, runner.check_log(rows, 'test', self.issuer))

    def test_Given_PublishedOrFailedRun_When_InProgress_Then_StopWithoutRetry(self):
        for item in (self.plan, self.test, self.info):
            for published in ('summary', 'everything', False, ''):
                item['publish'] = published
                with self.assertRaises(ValueError):
                    runner.run_plan(self.issuer, self.api)
            item.pop('publish')
        self.info.update(status='RUNNING', result='FAILED')
        with self.assertRaises(ValueError):
            runner.run_plan(self.issuer, self.api)
        self.assertFalse(any(call[1] == 'log/test' for call in self.calls))

    def test_Given_FinishedInfo_When_ConditionIsAbsent_Then_NoReceipt(self):
        self.logs.pop(2)
        with self.assertRaises(ValueError):
            runner.run_plan(self.issuer, self.api)

    def test_Given_SuccessLabel_When_UnsupportedOrConflictingMetadata_Then_Reject(self):
        for index, key, values in [
            (1, 'issuer', (None, 'other')), (2, 'http_status', (None, 500, 200.0)),
            (1, 'code_challenge_methods_supported', (None, [], ['plain'], ['S256', 'plain'])),
            (0, 'src', ('OIDCCCheckDiscEndpointGrantTypesSupportedDynamic',
                        'OIDCCCheckDiscEndpointResponseTypesSupportedDynamic')),
        ]:
            for value in values:
                rows = self.logs.copy()
                rows[index] = dict(rows[index], **{key: value})
                self.reject_log(rows)
        self.reject_log([dict(self.logs[0], src=self.logs[1]['src'], result='INFO'), *self.logs[1:]])
        self.reject_log([*self.logs[:-1], dict(self.logs[-1], time=14)])

    def test_Given_TransientFinalization_When_Waiting_Then_RequireSubsequentCompletion(self):
        replies = [self.plan, self.test, dict(self.info, status='WAITING', result='UNKNOWN'), self.info, self.logs]
        with patch('config_op.time.sleep') as sleep:
            result = runner.run_plan(self.issuer, lambda *args: replies.pop(0))
        sleep.assert_called_once_with(1)
        self.assertEqual(1, result['informational'])
        self.assertEqual([], replies)

    def test_Given_LateLog_When_Finished_Then_Reject(self):
        with patch('config_op.time.monotonic', side_effect=[0, 3, 91]), self.assertRaises(TimeoutError):
            runner.run_plan(self.issuer, self.api)

    def test_Given_MismatchedOrIncompleteInfo_When_Polled_Then_Reject(self):
        initial = self.info.copy()
        for field, value in [('testId', 'wrong'), ('planId', 'wrong'), ('testName', 'other'), ('version', '5.3.3'),
                             ('variant', {}), ('publish', 'public'), ('config', {'server': {}}),
                             ('status', 'INTERRUPTED'), ('status', 'ERROR'), ('result', 'SKIPPED'),
                             ('result', 'WARNING'), ('result', 'FAILED'), ('result', 'REVIEW')]:
            with self.subTest(field=field, value=value), self.assertRaises(ValueError):
                self.info = {**initial, field: value}
                runner.run_plan(self.issuer, self.api)

    def test_Given_UnexpectedModule_When_Selected_Then_StopBeforeRunning(self):
        module = self.plan['modules'][0]
        for modules in [[], [module, module], [dict(module, variant={})], [dict(module, instances=['used'])],
                        [dict(module, testModule='other')]]:
            self.plan['modules'] = modules
            with self.assertRaises(ValueError):
                runner.run_plan(self.issuer, self.api)
        self.assertTrue(all(call[1] == 'plan' for call in self.calls))

    def test_Given_WrongIssuerOrDuplicateKeys_When_Parsed_Then_Reject(self):
        for issuer in ['http://localhost:45501/', 'https://localhost:8443/', 'https://example.org:443/',
                       self.issuer + 'other', 'https://localhost:99999/']:
            with self.assertRaises(ValueError):
                runner.run_plan(issuer, self.api)
        self.assertFalse(self.calls)
        with self.assertRaises(ValueError):
            json.loads('{"result":"FAILED","result":"PASSED"}', object_pairs_hook=runner.unique)

    def test_Given_MissingOrReusedProviderReceipts_When_Loaded_Then_Reject(self):
        with tempfile.TemporaryDirectory() as directory:
            evidence = dict(testId='test1', planId='plan1', issuer=self.issuer, informational=1)
            (Path(directory) / 'PostgreSql.json').write_text(json.dumps(evidence))
            with self.assertRaises(FileNotFoundError):
                runner.receipts(directory)
            other = Path(directory) / 'SqlServer.json'
            for duplicate in (dict(evidence, testId='test2'), dict(evidence, planId='plan2')):
                other.write_text(json.dumps(duplicate))
                with self.assertRaises(ValueError):
                    runner.receipts(directory)
            other.write_text(json.dumps(dict(evidence, testId='test2', planId='plan2')))
            self.assertEqual({'SqlServer', 'PostgreSql'}, set(runner.receipts(directory)))

    def test_Given_DeadlineOrContainerMismatch_When_Running_Then_Reject(self):
        with patch('config_op.time.monotonic', side_effect=[0, 91]), self.assertRaises(TimeoutError):
            runner.run_plan(self.issuer, self.api)
        for image in ['unpinned true', runner.IMAGE + ' false']:
            with patch('config_op.subprocess.check_output', return_value=image), self.assertRaises(ValueError):
                runner.check_container()


if __name__ == '__main__':
    run(16)
