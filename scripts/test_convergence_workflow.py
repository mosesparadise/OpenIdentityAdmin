"""Independent positive and negative controls for workflow projections."""
import copy
from pathlib import Path
import subprocess
import unittest

from convergence import workflow

REVISION, TREE, RUN = 'a' * 40, 'b' * 40, 42


def snapshot():
    common = dict(run_attempt=1, head_sha=REVISION, status='completed', conclusion='success')
    jobs = [dict(common, id=index, name=name, run_id=RUN)
            for index, name in enumerate(sorted(workflow.inventory()), 1)]
    row = dict(common, id=RUN, total_count=len(jobs), jobs=jobs)
    return dict(common, schema=1, id=RUN, tree=TREE, repository='mosesparadise/OpenIdentityAdmin',
                event='push', head_branch='main', path='.github/workflows/verify.yml', attempts=[row])


def check(record, latest=1):
    return workflow.evaluate(record, REVISION, TREE, RUN, latest)


class WorkflowTests(unittest.TestCase):
    def test_all_reviewed_obligations_and_no_release_grant(self):
        data = snapshot()
        # Reviewed separately against main run 52985155710 and PR run 52985827241.
        inventory = Path(workflow.__file__).with_name('workflow_jobs.json')
        digest = subprocess.check_output(['git', 'hash-object', '--no-filters', str(inventory)])
        self.assertEqual('9af427a519d623c5d3360eda460bb74b283fbb0a', digest.decode().strip())
        self.assertEqual(155, len(data['attempts'][0]['jobs']))
        self.assertIn('Per-module coverage', workflow.inventory())
        self.assertIn('Verification acceptance', workflow.inventory())
        result = check(data)
        self.assertEqual([], result['blockers'])
        self.assertFalse(result['releaseApproved'])

    def test_substituted_candidate_or_truncated_response_fails(self):
        for field, value in [('event', 'pull_request'), ('id', RUN + 1), ('tree', REVISION),
                             ('head_sha', TREE), ('head_branch', 'other'), ('run_attempt', 2),
                             ('path', 'other'), ('schema', True), ('status', 'queued')]:
            with self.subTest(field=field), self.assertRaises(ValueError):
                check(dict(snapshot(), **{field: value}))
        data = snapshot()
        with self.assertRaises(ValueError):
            check(data, latest=2)
        row = data['attempts'][0]
        row['jobs'].pop()
        with self.assertRaises(ValueError):
            check(data)
        row['total_count'] -= 1
        self.assertEqual(['incomplete'], check(data)['blockers'])

    def test_duplicate_wrong_run_and_skipped_jobs(self):
        for field, value in [('id', 2), ('run_id', 43), ('run_attempt', 2), ('head_sha', TREE),
                             ('name', 'other'), ('name', sorted(workflow.inventory())[1])]:
            data = snapshot()
            data['attempts'][0]['jobs'][0][field] = value
            with self.subTest(field=field), self.assertRaises(ValueError):
                check(data)
        for conclusion in ('skipped', 'cancelled', 'timed_out', 'failure'):
            data = snapshot()
            data['attempts'][0]['jobs'][0]['conclusion'] = conclusion
            self.assertEqual(['unsuccessful'], check(data)['blockers'])

    def test_later_success_cannot_erase_first_failure(self):
        data = snapshot()
        first = data['attempts'][0]
        second = copy.deepcopy(first)
        first['conclusion'] = first['jobs'][0]['conclusion'] = 'failure'
        data['run_attempt'] = second['run_attempt'] = 2
        second['jobs'] = [dict(second['jobs'][0], run_attempt=2, id=156)]
        second['total_count'] = 1
        data['attempts'].append(second)
        self.assertEqual(['rerun', 'unsuccessful', 'incomplete'], check(data, latest=2)['blockers'])
        first['conclusion'] = first['jobs'][0]['conclusion'] = 'success'
        second['jobs'] = [dict(job, run_attempt=2, id=job['id'] + 155) for job in first['jobs']]
        second['total_count'] = 155
        self.assertEqual(['rerun'], check(data, latest=2)['blockers'])
