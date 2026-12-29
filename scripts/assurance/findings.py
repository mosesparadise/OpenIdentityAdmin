"""Reconcile private independent-review and retest records without publishing identities."""
from collections import Counter
from datetime import datetime, timezone
import sys

from . import private
from .reviews import register, require

ROLES = frozenset(('platform-administrator', 'application-administrator', 'identity-administrator', 'auditor'))
SCOPE = frozenset(('authenticated_administration', 'protocol_abuse', 'authorization', 'credentials', 'account_recovery'))
SEVERITIES = frozenset(('critical', 'high', 'medium', 'low', 'informational'))
FINDING_FIELDS = 'id controls severity exploitability disposition owner due correction retest'


def identifiers(values, minimum):
    require(isinstance(values, list) and len(values) >= minimum, 'identifier list')
    result = {private.identity(value) for value in values}
    require(len(result) == len(values), 'duplicate identifier')
    return result


def assessment(record, today):
    private.exact(record, 'schema revision configuration original report reviewed assessor contributors roles scope count findings')
    require(type(record['schema']) is int and record['schema'] == 1, 'version')
    original = record['original']
    private.exact(original, 'revision configuration')
    private.hexadecimal(original['revision'], 40)
    private.hexadecimal(original['configuration'])
    private.hexadecimal(record['report'])
    reviewed = register.calendar(record['reviewed'], 'reviewed')
    require(reviewed <= today, 'future assessment')
    team = identifiers(record['contributors'], 1)
    require(private.identity(record['assessor']) not in team, 'self-review')
    require(identifiers(record['roles'], 2) <= ROLES, 'administrative roles')
    require(identifiers(record['scope'], 1) >= SCOPE, 'assessment scope')
    require(type(record['count']) is int and isinstance(record['findings'], list) and
            len(record['findings']) == record['count'], 'finding count')
    return team, reviewed


def follow_up(row, team, reviewed, today, revision, configuration):
    change, check = row['correction'], row['retest']
    if change is None:
        require(check is None, 'retest without correction')
        return 'open'
    private.exact(change, 'reference applied')
    private.identity(change['reference'])
    applied = register.calendar(change['applied'], 'applied')
    require(reviewed <= applied <= today, 'correction date')
    if check is None:
        return 'awaiting_retest'
    private.exact(check, 'revision configuration reviewer tested evidence result')
    private.candidate(check, revision, configuration)
    require(private.identity(check['reviewer']) not in team and check['reviewer'] != row['owner'], 'dependent retest')
    private.hexadecimal(check['evidence'])
    require(applied <= register.calendar(check['tested'], 'tested') <= today, 'retest date')
    require(check['result'] in ('passed', 'failed'), 'retest outcome')
    return 'retested' if check['result'] == 'passed' else 'failed_retest'


def classify(row, controls):
    private.exact(row, FINDING_FIELDS)
    require(identifiers(row['controls'], 1) <= controls, 'unknown control')
    require(row['severity'] in SEVERITIES and row['exploitability'] in ('yes', 'no', 'unknown'), 'risk')
    if row['exploitability'] == 'no':
        private.hexadecimal(row['disposition'])
    else:
        require(row['disposition'] is None, 'unresolved disposition')
    private.identity(row['owner'])
    return register.calendar(row['due'], 'due')


def evaluate(record, revision, configuration, today=None):
    today = today or datetime.now(timezone.utc).date()
    team, reviewed = assessment(record, today)
    private.candidate(record, revision, configuration)
    controls = {item['control_id'] for item in register.snapshot(today=today)[0]}
    counts, residual, blockers, seen = Counter(), Counter(), Counter(), set()
    if record['original'] != {'revision': revision, 'configuration': configuration}:
        blockers['assessment_scope_changed'] = 1
    for row in record['findings']:
        due = classify(row, controls)
        require(row['owner'] != record['assessor'], 'assessor owns risk')
        identifier = private.identity(row['id'])
        require(identifier not in seen, 'duplicate finding')
        seen.add(identifier)
        state = follow_up(row, team, reviewed, today, revision, configuration)
        counts[state] += 1
        if row['retest'] is not None:
            require(row['retest']['evidence'] != record['report'], 'original evidence reused')
        if state == 'retested':
            continue
        residual[row['severity']] += 1
        if state != 'open':
            blockers[state] += 1
        if row['severity'] in ('critical', 'high') and row['exploitability'] != 'no':
            blockers['unresolved_serious_risk'] += 1
        if due < today:
            blockers['overdue'] += 1
    return {'scope': 'declared-findings', 'count': len(seen), 'states': dict(counts),
            'residual': dict(residual), 'blockers': dict(blockers),
            'independence_verified': False, 'release_approval': False}


if __name__ == '__main__':
    sys.exit(private.run(sys.argv[1:], evaluate))
