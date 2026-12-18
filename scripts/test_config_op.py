"""Offline runner controls only. These synthetic responses are never conformance evidence."""
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch
import config_op as runner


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
        self.logs = [dict(startBlock=True), dict(result='INFO'), dict(result='SUCCESS')]
        self.calls = []

    def api(self, method, path, query=None, body=None):
        self.calls.append((method, path, query, body))
        return {'plan': self.plan, 'runner': self.test, 'info/test': self.info, 'log/test': self.logs}[path]

    def test_complete_private_plan(self):
        result = runner.run_plan(self.issuer, self.api)
        self.assertEqual(result, dict(issuer=self.issuer, planId='plan', testId='test'))
        self.assertEqual(self.calls, [
            ('POST', 'plan', dict(planName=self.plan['name'], variant='{}'), {'server': self.server}),
            ('POST', 'runner', dict(test=self.module, plan='plan', variant=json.dumps(self.variant)), None),
            ('GET', 'info/test', None, None),
            ('GET', 'log/test', None, None)])

    def test_missing_or_contradictory_log(self):
        for records in [[], [{}], [dict(result='INFO')], *(
                [dict(result='SUCCESS'), dict(result=value)] for value in ('WARNING', 'FAILURE', 'SKIPPED', 'REVIEW'))]:
            self.logs = records
            with self.subTest(records=records), self.assertRaises(ValueError):
                runner.run_plan(self.issuer, self.api)

    def test_mismatched_or_incomplete_result(self):
        initial = self.info.copy()
        for field, value in [('testId', 'wrong'), ('planId', 'wrong'), ('testName', 'other'), ('version', '5.3.3'),
                             ('variant', {}), ('publish', 'public'), ('config', {'server': {}}),
                             ('status', 'INTERRUPTED'), ('status', 'WAITING'), ('result', 'SKIPPED'),
                             ('result', 'WARNING'), ('result', 'FAILED'), ('result', 'REVIEW')]:
            with self.subTest(field=field, value=value), self.assertRaises(ValueError):
                self.info = {**initial, field: value}
                runner.run_plan(self.issuer, self.api)

    def test_module_selection_is_exact(self):
        module = self.plan['modules'][0]
        for modules in [[], [module, module], [dict(module, variant={})], [dict(module, instances=['used'])],
                        [dict(module, testModule='other')]]:
            self.plan['modules'] = modules
            with self.assertRaises(ValueError):
                runner.run_plan(self.issuer, self.api)
        self.assertTrue(all(call[1] == 'plan' for call in self.calls))

    def test_issuer_and_duplicate_keys(self):
        for issuer in ['http://localhost:45501/', 'https://localhost:8443/', 'https://example.org:443/',
                       self.issuer + 'other', 'https://localhost:99999/']:
            with self.assertRaises(ValueError):
                runner.run_plan(issuer, self.api)
        self.assertFalse(self.calls)
        with self.assertRaises(ValueError):
            json.loads('{"result":"FAILED","result":"PASSED"}', object_pairs_hook=runner.unique)

    def test_both_provider_receipts_must_be_present_and_independent(self):
        with tempfile.TemporaryDirectory() as directory:
            evidence = dict(testId='test1', planId='plan1', issuer=self.issuer)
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

    def test_deadline_and_container_pin(self):
        with patch('config_op.time.monotonic', side_effect=[0, 91]), self.assertRaises(TimeoutError):
            runner.run_plan(self.issuer, self.api)
        for image in ['unpinned true', runner.IMAGE + ' false']:
            with patch('config_op.subprocess.check_output', return_value=image), self.assertRaises(ValueError):
                runner.check_container()


if __name__ == '__main__':
    unittest.main()
