"""Offline review of a trusted projection of GitHub Actions run and attempt records."""
import json
from pathlib import Path
import subprocess
import sys

if __package__ == 'convergence':
    from assurance import private
else:
    from ..assurance import private

require = private.require
REPOSITORY = 'mosesparadise/OpenIdentityAdmin'
WORKFLOW = '.github/workflows/verify.yml'
TERMINAL = {'success', 'failure', 'cancelled', 'skipped', 'timed_out', 'action_required',
            'neutral', 'stale', 'startup_failure'}


def inventory():
    names = json.loads(Path(__file__).with_name('workflow_jobs.json').read_bytes())
    require(isinstance(names, list) and len(names) == 155 and names == sorted(set(names))
            and all(isinstance(name, str) and name.strip() for name in names), 'job inventory')
    return set(names)


def number(value):
    require(type(value) is int and value > 0, 'positive integer')
    return value


def completed(record):
    require(record['status'] == 'completed' and record['conclusion'] in TERMINAL, 'unfinished or unknown result')
    return record['conclusion'] == 'success'


def attempt(row, index, run, revision, expected, seen):
    private.exact(row, 'id run_attempt head_sha status conclusion total_count jobs')
    require(number(row['id']) == run and number(row['run_attempt']) == index and
            row['head_sha'] == revision, 'mixed attempts')
    success = completed(row)
    jobs = row['jobs']
    require(isinstance(jobs, list) and type(row['total_count']) is int and len(jobs) == row['total_count'],
            'incomplete pagination')
    names = set()
    unsuccessful = 0
    for job in jobs:
        private.exact(job, 'id name run_id run_attempt head_sha status conclusion')
        uid = number(job['id'])
        require(uid not in seen and number(job['run_id']) == run and number(job['run_attempt']) == index
                and job['head_sha'] == revision, 'mixed or repeated job')
        require(job['name'] in expected and job['name'] not in names, 'unreviewed or duplicate job')
        names.add(job['name'])
        seen.add(uid)
        unsuccessful += int(not completed(job))
    return dict(attempt=index, successful=success, missing=len(expected - names), unsuccessful=unsuccessful)


def evaluate(record, revision, tree, run, latest_attempt):
    private.exact(record, 'schema repository path event head_branch head_sha tree id run_attempt status conclusion attempts')
    require(number(record['schema']) == 1 and record['repository'] == REPOSITORY and record['path'] == WORKFLOW,
            'workflow identity')
    require(record['event'] in ('push', 'workflow_dispatch', 'schedule') and record['head_branch'] == 'main',
            'require direct main run')
    require(record['head_sha'] == private.hexadecimal(revision, 40) and record['tree'] == private.hexadecimal(tree, 40)
            and number(record['id']) == number(run), 'candidate identity')
    latest = completed(record)
    rows = record['attempts']
    require(isinstance(rows, list) and len(rows) == number(record['run_attempt']) == number(latest_attempt), 'attempt history')
    expected, seen = inventory(), set()
    history = [attempt(row, index, run, revision, expected, seen) for index, row in enumerate(rows, 1)]
    require(record['conclusion'] == rows[-1]['conclusion'], 'latest result mismatch')
    blockers = []
    if len(history) != 1:
        blockers.append('rerun')
    if not latest or any(not item['successful'] or item['unsuccessful'] for item in history):
        blockers.append('unsuccessful')
    if any(item['missing'] for item in history):
        blockers.append('incomplete')
    return dict(attempts=history, blockers=blockers, releaseApproved=False)


def main(args):
    try:
        path, revision, tree, run, latest_attempt, digest = args
        commit = private.hexadecimal(revision, 40)
        actual = subprocess.check_output(['git', '--no-replace-objects', 'rev-parse', '--verify', commit + '^{commit}^{tree}'],
                                         cwd=Path(__file__).resolve().parents[2], stderr=subprocess.DEVNULL)
        require(actual.decode().strip() == tree, 'git tree')
        result = evaluate(private.pinned(path, [digest]), revision, tree, int(run), int(latest_attempt))
    except (*private.ERRORS, subprocess.SubprocessError):
        print('Invalid or unavailable workflow evidence.', file=sys.stderr)
        return 1
    print(json.dumps(result, sort_keys=True))
    return 2 if result['blockers'] else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
