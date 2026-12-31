"""Report blockers from an independently pinned private review. Never authorize release."""
from decimal import Decimal
import json
from pathlib import Path
import subprocess
import sys

from assurance import private
from check_assurance import require, unique_object
from convergence import requirements, workflow
from mutation_outcomes import inventory, reconcile
from verify_mutations import ROOT, manifest

PROVIDERS = ('PostgreSql', 'SqlServer')
PAIRED = ('installation', 'upgrade', 'recovery', 'rolling-restart', 'key-rotation', 'capacity', 'enforcement', 'config-op',
          'registration', 'access-change', 'admin-recovery', 'investigation',
          'chromium', 'webkit', 'firefox')
SHARED = ('management-contracts', 'protocol-decisions', 'service-lifetimes', 'frontend-coverage',
          'critical-decisions', 'regressions', 'intermittent-failures', 'visual-review', 'assistive-tools',
          'wcag', 'creation-timing', 'deployment', 'availability', 'asvs', 'independent-assessment',
          'findings', 'supply-chain', 'signing', 'redistribution', 'privacy', 'custody', 'release-profile',
          'basic-op', 'certification', 'representative')


def criteria():
    """Follow the requirement matrix and surface the cross-cutting decisions explicitly."""
    keys = set(SHARED)
    for name in PAIRED:
        keys.update(name + '/' + provider for provider in PROVIDERS)
    for row in requirements.matrix():
        if row.scope == 'Later':
            continue
        if row.scope == 'Shared':
            keys.add(row.id)
        else:
            keys.update(row.id + '/' + provider for provider in PROVIDERS)
    return keys


def review(records):
    expected = criteria()
    require(isinstance(records, dict) and records.keys() <= expected, 'unexpected criterion')
    blockers = sorted(expected - records.keys())
    for key, decision in records.items():
        private.exact(decision, 'outcome reviewer evidence')
        require(decision['outcome'] in ('verified', 'failed', 'pending'), 'outcome')
        if decision['outcome'] != 'verified':
            blockers.append(key)
        for field in ('reviewer', 'evidence'):
            if decision[field] is not None:
                require(private.hexadecimal(decision[field]) != '0' * 64, 'empty reference')
            elif decision['outcome'] != 'pending':
                raise ValueError('missing decision reference')
    return sorted(blockers)


def count(value):
    require(type(value) is int and value >= 0, 'invalid coverage count')
    return value


def coverage(data, revision, tree, run, attempt):
    """Validate the integer projection of the original-method bounds report."""
    private.exact(data, 'commit tree runId runAttempt modules')
    require((data['commit'], data['tree'], data['runId'], data['runAttempt']) ==
            (revision, tree, str(run), str(attempt)), 'coverage identity')
    policy = json.loads((ROOT / 'eng/coverage-policy.json').read_text(), parse_float=Decimal,
                        object_pairs_hook=unique_object, parse_constant=private.reject_number)
    expected = set(policy['requiredModules'])
    require(len(expected) == len(policy['requiredModules']) == 17 and
            (policy['minimumLineCoverage'], policy['minimumBranchCoverage']) == (Decimal('0.9'), Decimal('0.8')), 'policy')
    require(isinstance(data['modules'], list), 'modules')
    blockers = []
    for row in data['modules']:
        private.exact(row, 'module linesCovered linesTotal branchesCoveredLowerBound branchesTotal zeroBranchPopulation')
        module = row['module']
        require(module in expected, 'unknown or repeated module')
        expected.remove(module)
        lines, total = count(row['linesCovered']), count(row['linesTotal'])
        branches, population = count(row['branchesCoveredLowerBound']), count(row['branchesTotal'])
        require(0 < total and lines <= total and branches <= population and
                row['zeroBranchPopulation'] is (population == 0), 'invalid coverage')
        empty = module in ('IdentityPlatform.Database.PostgreSql.Hosting', 'IdentityPlatform.Database.SqlServer.Hosting')
        if 10 * lines < 9 * total or 5 * branches < 4 * population or (population == 0) != empty:
            blockers.append(module)
    return sorted(blockers + list(expected))


def mutation_job(suite, provider):
    if suite == 'sample':
        return 'Sample authority mutations'
    if suite in ('applications', 'catalogue', 'application-lifecycle', 'application-grants'):
        return 'Application mutations ' + provider
    prefix = {'issuer': 'Critical', 'managed-applications': 'Managed application'}
    return prefix.get(suite, suite.replace('-', ' ').capitalize()) + ' mutations ' + provider


def mutation_pins(records, history):
    """Match each retained report to a successful job in the final attempt."""
    require(history is not None and isinstance(records, dict), 'missing mutation provenance')
    jobs = {row['name']: row['id'] for row in history['attempts'][-1]['jobs'] if row['conclusion'] == 'success'}
    pins, bundles = {}, {}
    for name, suite, provider in inventory():
        record = records[name]
        private.exact(record, 'run attempt job artifact archive report')
        job = mutation_job(suite, provider)
        require(workflow.number(record['run']) == history['id'] and
                workflow.number(record['attempt']) == history['run_attempt'] and
                workflow.number(record['job']) == jobs.get(job), 'mutation source job')
        bundle = workflow.number(record['artifact']), private.hexadecimal(record['archive'])
        require(bundle[1] != '0' * 64 and bundles.setdefault(job, bundle) == bundle, 'artifact mismatch')
        pins[name] = private.hexadecimal(record['report'])
    require(pins.keys() == records.keys() and len({v[0] for v in bundles.values()}) == len(bundles) == 19,
            'mutation artifact inventory')
    return pins


def evaluate(data, folder, revision, tree, configuration, run, attempt):
    private.exact(data, 'schema revision tree configuration run attempt workflow coverage mutationDigests decisions')
    private.candidate(data, revision, configuration)
    require(configuration != '0' * 64, 'empty configuration')
    require(workflow.number(data['schema']) == 1 and data['tree'] == private.hexadecimal(tree, 40) and
            workflow.number(data['run']) == run and workflow.number(data['attempt']) == attempt, 'identity')
    reviewed = review(data['decisions'])
    blockers = ['decisions'] if reviewed else []
    history, modules = [], []
    if data['workflow'] is None:
        blockers.append('workflow')
    else:
        summary = workflow.evaluate(data['workflow'], revision, tree, run, attempt)
        history = summary['attempts']
        blockers.extend('workflow/' + label for label in summary['blockers'])
    if data['coverage'] is None:
        blockers.append('coverage')
    else:
        modules = coverage(data['coverage'], revision, tree, run, attempt)
        if modules:
            blockers.append('coverage')
    if data['mutationDigests'] is None:
        blockers.append('mutations')
    else:
        pins = mutation_pins(data['mutationDigests'], data['workflow'])
        reconcile(folder / 'mutations', ROOT, revision, manifest, pins=pins)
    return dict(revision=revision, tree=tree, configuration=configuration, run=run, attempt=attempt,
                blockers=blockers, pendingOrFailed=reviewed, coverageGaps=modules, attempts=history,
                releaseApproved=False)


def git(*args):
    return subprocess.check_output(['git', '--no-replace-objects', *args], cwd=ROOT, stderr=subprocess.DEVNULL).decode().strip()


def main(args):
    try:
        if args == ['--inventory']:
            print(json.dumps(sorted(criteria())))
            return 0
        path, revision, tree, configuration, run, attempt, digest = args
        require(git('rev-parse', 'HEAD') == revision and git('rev-parse', 'HEAD^{tree}') == tree and
                not git('status', '--porcelain', '--untracked-files=all'), 'candidate checkout')
        data = private.pinned(path, [digest])
        result = evaluate(data, Path(path).parent, revision, tree, configuration, int(run), int(attempt))
    except (*private.ERRORS, subprocess.SubprocessError):
        print('Invalid or unavailable candidate evidence.', file=sys.stderr)
        return 1
    print(json.dumps(result, sort_keys=True))
    return 2 if result['blockers'] else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
