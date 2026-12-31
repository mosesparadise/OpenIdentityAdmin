"""Reconcile exact native mutation outcomes against a trusted, clean Linux checkout."""
import hashlib
import json
import math
import os
from pathlib import Path
import subprocess
import sys

from assurance import private
from check_assurance import require, unique_object

# Keep selection independent from report-supplied display names, including shared theories.
ARGUMENTS = {
    'pkce-proof': 'failure: "wrong-verifier"',
    'browser-binding': 'wrongCookie: True',
    'account-eligibility': 'mutation: "disabled"',
    'session-eligibility': 'mutation: "session-revoked"',
    'grant-batch-limit': 'authorizations: 9, tokens: 1',
    'grant-frozen-output': 'defect: MemoryOutput',
    'application-lifecycle-permission': 'enabled: False, expireMfa: False',
    'application-audit-atomicity': 'defect: AuditDeleted',
    'application-credential-expiry': 'defect: CredentialExpired',
    'retirement-dual-permission': 'permission: "grants.revoke"',
    'retirement-current-authority': 'expireMfa: False',
    'retirement-receipt-persistence': 'receipt: True',
    'retirement-policy-persistence': 'receipt: False',
    'application-scope-permission-verification': 'change: 0',
    'governance-current-grants': 'permission: "administrators.assign"',
    'governance-audit': 'condition: "audit-insert-denied"',
    'governance-last-administrator': 'variant: "remove-membership"',
    'governance-stale-proof': 'condition: "proof-expires"',
    'managed-explicit-consent': 'approve: False',
    'managed-claim-isolation': 'target: "access"',
    'managed-request-consumption': 'exchange: False',
    'managed-code-consumption': 'exchange: True',
    'managed-current-credential': 'exchange: True, defect: Credential',
    'managed-email-consent': 'requested: "openid", verified: False',
    'managed-userinfo-current-policy': 'change: ConsentText',
    'managed-userinfo-publication': 'failure: Callback',
}
SUITES = (
    'issuer', 'administrator', 'administrator-protocol', 'governance', 'pilot-replay', 'browser-session',
    'applications', 'application-grants', 'catalogue', 'application-lifecycle', 'application-retirement',
    'managed-applications', 'sample',
)
COUNTS = 'total passed failed skipped seconds tests'
KILL = 'killed_by_demonstrated_bypass'


def identity(item, provider):
    if provider == 'unit':
        return item['method']
    extra = ARGUMENTS.get(item['id'])
    suffix = ', ' + extra if extra else ''
    return f'{item["method"]}(provider: "{provider}"{suffix})'


def execution(record, tests, failed):
    total = len(tests)
    for key, expected in [('total', total), ('passed', total - failed), ('failed', failed), ('skipped', 0)]:
        require(type(record[key]) is int and record[key] == expected, 'execution counters')
    seconds = record['seconds']
    require(type(seconds) in (int, float) and math.isfinite(seconds) and seconds >= 0, 'execution time')
    require(record['tests'] == sorted(tests), 'selected identities')


def source_hashes(root, items):
    originals, mutants = {}, {}
    for item in items:
        data = (root / item['path']).read_bytes()
        before, after = item['before'].encode(), item['after'].encode()
        require(data.count(before) == 1 and before != after, 'source anchor')
        originals[item['path']] = hashlib.sha256(data).hexdigest()
        mutants[item['id']] = hashlib.sha256(data.replace(before, after)).hexdigest()
    return originals, mutants


def validate(report, root, revision, suite, provider, items):
    private.exact(report, 'version suite provider commit source_sha256 mutations baseline restored source_restored')
    require(type(report['version']) is int and report['version'] == 1, 'version')
    require((report['commit'], report['suite'], report['provider']) ==
            (private.hexadecimal(revision, 40), suite, provider), 'candidate or suite mismatch')
    require(report['source_restored'] is True, 'restoration')
    originals, mutants = source_hashes(root, items)
    require(report['source_sha256'] == originals, 'source hashes')
    tests = [identity(item, provider) for item in items]
    require(tests and len(set(tests)) == len(mutants) == len(items), 'ambiguous inventory')
    for phase in ('baseline', 'restored'):
        private.exact(report[phase], COUNTS)
        execution(report[phase], tests, 0)
    rows = report['mutations']
    require(isinstance(rows, list) and len(rows) == len(items), 'missing or extra executions')
    for item, row, test in zip(items, rows, tests, strict=True):
        private.exact(row, 'id mutant_sha256 verdict ' + COUNTS)
        require(row['id'] == item['id'] and row['mutant_sha256'] == mutants[item['id']], 'mutation identity')
        require(row['verdict'] == KILL, 'unresolved mutation')
        execution(row, [test], 1)
    return len(rows)


def inventory():
    for suite in SUITES:
        for provider in (('unit',) if suite == 'sample' else ('PostgreSql', 'SqlServer')):
            folder = provider if suite == 'issuer' else suite + '-' + provider
            yield folder, suite, provider


def check_directory(folder, root):
    folder = folder.absolute()
    require(folder.resolve(strict=True) == folder and not folder.is_relative_to(root), 'private directory')
    info = folder.stat()
    require(folder.is_dir() and info.st_uid == os.geteuid() and not info.st_mode & 0o077, 'directory mode')


def reconcile(folder, root, revision, manifest, *, pins=None):
    check_directory(folder, root)
    paths = {folder / name: (suite, provider) for name, suite, provider in inventory()}
    require(len(paths) == 25 and set(folder.iterdir()) == set(paths), 'suite folders')
    if pins is not None:
        require(isinstance(pins, dict) and set(pins) == {path.name for path in paths}, 'report digests')
    count = 0
    for path, (suite, provider) in paths.items():
        check_directory(path, root)
        report = path / 'evidence.json'
        require(set(path.iterdir()) == {report}, 'suite contents')
        # The native runner emits fractional seconds. Only the timing field accepts a float.
        content = private.read_bytes(report)
        if pins is not None:
            require(hashlib.sha256(content).hexdigest() == private.hexadecimal(pins[path.name]), 'report digest')
        data = json.loads(content.decode('utf-8'), object_pairs_hook=unique_object,
                          parse_constant=private.reject_number)
        count += validate(data, root, revision, suite, provider, manifest(root, suite))
    require(count == 163, 'reviewed inventory changed')
    return count


def main(args):
    from verify_mutations import ROOT, manifest
    try:
        folder, revision = args
        head = subprocess.check_output(['git', 'rev-parse', 'HEAD'], cwd=ROOT, stderr=subprocess.DEVNULL)
        status = subprocess.check_output(['git', 'status', '--porcelain', '--untracked-files=all'],
                                         cwd=ROOT, stderr=subprocess.DEVNULL)
        require(not status and head.decode().strip() == revision, 'checkout')
        count = reconcile(Path(folder), ROOT, revision, manifest)
    except (*private.ERRORS, subprocess.SubprocessError):
        print('Mutation evidence incomplete or invalid. Retain for private review.', file=sys.stderr)
        return 1
    print(f'Reconciled {count} mutant executions. Independent review remains required.')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
