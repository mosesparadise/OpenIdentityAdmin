"""Exercise the candidate CLI with a local synthetic commit and owner-only evidence."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest

import check_convergence as gate
from test_convergence import CONFIGURATION, RUN, record
from test_mutation_outcomes import fixture

ENV = dict(PATH=os.environ['PATH'], GIT_CONFIG_NOSYSTEM='1', GIT_CONFIG_GLOBAL=os.devnull, LC_ALL='C.UTF-8')


def git(root, *args):
    return subprocess.check_output(['git', *args], cwd=root, env=ENV, timeout=20).decode().strip()


def checkout(root):
    """Copy the reviewed inputs only, leaving the developer checkout untouched."""
    source = gate.ROOT
    files = {gate.requirements.PRD, gate.requirements.MATRIX, Path('docs/roadmap.md'),
             Path('eng/coverage-policy.json'), Path('scripts/convergence/workflow_jobs.json')}
    files.update(p.relative_to(source) for p in (source / 'eng').glob('*-mutations.json'))
    files.update(Path(filename) for item in gate.requirements.matrix() for filename in item.sources)
    files.update(Path(item['path']) for _, suite, _ in gate.inventory() for item in gate.manifest(source, suite))
    files.update(Path(name) for name in git(source, 'ls-files', 'scripts').splitlines() if name.endswith('.py'))
    root.mkdir(mode=0o700)
    for path in files:
        (root / path).parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(source / path, root / path)
    git(root, 'init', '--quiet', '--template=')
    git(root, 'add', '.')
    git(root, '-c', 'user.name=Fixture', '-c', 'user.email=fixture@example.invalid',
        'commit', '--no-gpg-sign', '--quiet', '-m', 'Synthetic review inputs')
    return git(root, 'rev-parse', 'HEAD'), git(root, 'rev-parse', 'HEAD^{tree}')


def save(path, value):
    path.write_bytes(json.dumps(value, sort_keys=True).encode())
    path.chmod(0o600)
    return hashlib.sha256(path.read_bytes()).hexdigest()


def prepare(directory, revision, tree):
    """Build a complete synthetic projection with actual source edit hashes."""
    data = record()
    data.update(revision=revision, tree=tree, mutationDigests={})
    data['coverage'].update(commit=revision, tree=tree)
    data['workflow'].update(head_sha=revision, tree=tree)
    first = data['workflow']['attempts'][0]
    first.update(head_sha=revision)
    jobs = {}
    for job in first['jobs']:
        job.update(head_sha=revision)
        jobs[job['name']] = job['id']
    for key in gate.criteria():
        evidence = hashlib.sha256(key.encode()).hexdigest()
        data['decisions'][key] = dict(outcome='verified', reviewer='e' * 64, evidence=evidence)
    folder = directory / 'mutations'
    folder.mkdir(mode=0o700)
    for name, suite, provider in gate.inventory():
        target = folder / name
        target.mkdir(mode=0o700)
        report = fixture(suite, provider)
        report.update(commit=revision)
        job = jobs[gate.mutation_job(suite, provider)]
        data['mutationDigests'][name] = dict(run=RUN, attempt=1, job=job, artifact=job + 500,
                                             archive=hashlib.sha256(str(job).encode()).hexdigest(),
                                             report=save(target / 'evidence.json', report))
    return data


class RehearsalTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.folder = Path(directory.name).resolve()
        self.root = self.folder / 'checkout'
        self.revision, self.tree = checkout(self.root)
        self.data = prepare(self.folder, self.revision, self.tree)

    def run_record(self, filename, expected, *, wrong_pin=False):
        record_path = self.folder / filename
        pin = save(record_path, self.data)
        command = [sys.executable, '-E', '-B', 'scripts/check_convergence.py', str(record_path),
                   self.revision, self.tree, CONFIGURATION, str(RUN), '1', '0' * 64 if wrong_pin else pin]
        result = subprocess.run(command, cwd=self.root, env=ENV, capture_output=True, timeout=30, text=True)
        self.assertEqual(expected, result.returncode, 'Unexpected candidate command status')
        if expected == 1:
            self.assertFalse(bool(result.stdout), 'Rejected evidence produced output')
            self.assertTrue(result.stderr == 'Invalid or unavailable candidate evidence.\n', 'Unexpected diagnostic')
            return None
        self.assertFalse(bool(result.stderr), 'Unexpected diagnostic')
        output = json.loads(result.stdout)
        self.assertFalse(output['releaseApproved'])
        self.assertEqual(self.revision, output['revision'])
        return output

    def test_incomplete_then_complete_preserves_the_first_record(self):
        proof = self.data['decisions'].pop('wcag')
        self.data['coverage']['modules'][0]['linesCovered'] = 8
        failed = self.run_record('initial.json', 2)
        initial = (self.folder / 'initial.json').read_bytes()
        self.assertEqual(['wcag'], failed['pendingOrFailed'])
        self.assertEqual(['IdentityPlatform.Core'], failed['coverageGaps'])
        self.data['coverage']['modules'][0]['linesCovered'] = 9
        self.data['decisions']['wcag'] = proof
        self.assertEqual([], self.run_record('corrected.json', 0)['blockers'])
        self.assertEqual(initial, (self.folder / 'initial.json').read_bytes())

    def test_stale_or_inconsistent_evidence_never_grants_approval(self):
        self.run_record('wrong-pin.json', 1, wrong_pin=True)
        self.data['decisions']['asvs']['reviewer'] = 'private-canary'
        self.run_record('private-input.json', 1)
        self.data['decisions']['asvs']['reviewer'] = 'e' * 64
        jobs = self.data['workflow']['attempts'][0]['jobs']
        selected = next(job for job in jobs if job['name'] == 'Administrator UI')
        selected['conclusion'] = 'failure'
        self.assertIn('workflow/unsuccessful', self.run_record('failed-job.json', 2)['blockers'])
        selected['conclusion'] = 'success'
        (self.root / 'untracked').touch()
        self.run_record('dirty.json', 1)

    def test_changed_bytes_and_survivors_fail_even_with_reviewed_decisions(self):
        target = self.folder / 'mutations' / 'sample-unit' / 'evidence.json'
        target.write_bytes(target.read_bytes() + b'\n')
        self.run_record('changed.json', 1)
        report = json.loads(target.read_bytes())
        report['mutations'][0]['verdict'] = 'survived'
        self.data['mutationDigests']['sample-unit']['report'] = save(target, report)
        self.run_record('survivor.json', 1)


if __name__ == '__main__':
    unittest.main()
