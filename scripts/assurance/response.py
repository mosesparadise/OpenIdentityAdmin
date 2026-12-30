"""Compare private vulnerability follow-up with an independently pinned intake and its original deadlines."""
from collections import Counter
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import sys

from . import findings, private
from .reviews import register, require

SOURCES = {'dependency', 'internal', 'external', 'assessment', 'incident'}


def intake(report, today):
    private.exact(report, 'schema count cases')
    require(type(report['schema']) is int and report['schema'] == 1, 'intake schema')
    cases = report['cases']
    require(type(report['count']) is int and isinstance(cases, list) and report['count'] == len(cases), 'case count')
    result = {}
    for row in cases:
        private.exact(row, 'id revision configuration source component evidence received severity owner triageDue due')
        private.hexadecimal(row['revision'], 40)
        private.hexadecimal(row['configuration'])
        case = private.identity(row['id'])
        require(case not in result, 'duplicate case')
        require(row['source'] in SOURCES and row['severity'] in findings.SEVERITIES, 'classification')
        private.identity(row['component'])
        private.identity(row['owner'])
        private.hexadecimal(row['evidence'])
        received = register.calendar(row['received'], 'received')
        triage_due = register.calendar(row['triageDue'], 'triage deadline')
        due = register.calendar(row['due'], 'resolution deadline')
        require(received <= today and received <= triage_due <= due, 'timeline')
        result[case] = row
    return result


def disposition(original, row, revision, configuration, today, reviewed):
    triage = row['triage']
    recheck = register.calendar(triage['recheck'], 'recheck')
    require(recheck > reviewed and triage['reviewer'] != original['owner'], 'independent disposition')
    require(row['correction'] is None and row['retest'] is None, 'inconsistent disposition')
    if (triage['revision'], triage['configuration']) != (revision, configuration):
        private.candidate(triage, original['revision'], original['configuration'])
        return 'scope_changed'
    return 'recheck_due' if today >= recheck else 'not_affected'


def review(original, row, revision, configuration, today):
    private.exact(row, 'triage correction retest')
    triage = row['triage']
    if triage is None:
        require(row['correction'] is None and row['retest'] is None, 'missing triage')
        return 'untriaged', None, None
    private.exact(triage, 'revision configuration reviewed reviewer outcome evidence recheck')
    reviewed = register.calendar(triage['reviewed'], 'triage')
    require(register.calendar(original['received'], 'received') <= reviewed <= today, 'triage date')
    reviewer = private.identity(triage['reviewer'])
    require(private.hexadecimal(triage['evidence']) != original['evidence'], 'reused evidence')
    outcome = triage['outcome']
    if outcome == 'not-affected':
        return disposition(original, row, revision, configuration, today, reviewed), reviewed, reviewed
    private.candidate(triage, original['revision'], original['configuration'])
    require(outcome in ('affected', 'unknown') and triage['recheck'] is None, 'triage outcome')
    require(outcome == 'affected' or row['correction'] is None, 'unresolved applicability')
    team = {reviewer}
    case = {**row, 'owner': original['owner']}
    if row['correction'] is not None:
        change = row['correction']
        private.exact(change, 'reference applied implementers')
        team.update(findings.identifiers(change['implementers'], 1))
        case['correction'] = {k: change[k] for k in ('applied', 'reference')}
    state = findings.follow_up(case, team, reviewed, today, revision, configuration)
    check = row['retest']
    if check is not None:
        require(check['evidence'] not in (original['evidence'], triage['evidence']), 'reused evidence')
    if state == 'retested':
        return state, reviewed, register.calendar(check['tested'], 'retest')
    return state if state != 'open' else outcome, reviewed, None


def evaluate(report, tracking, revision, configuration, today=None):
    today = today or datetime.now(timezone.utc).date()
    cases = intake(report, today)
    private.exact(tracking, 'schema revision configuration cases intake')
    private.hexadecimal(tracking['intake'])
    require(type(tracking['schema']) is int and tracking['schema'] == 1, 'response schema')
    private.candidate(tracking, revision, configuration)
    rows = tracking['cases']
    require(isinstance(rows, dict) and rows.keys() == cases.keys(), 'response inventory')
    states, blockers, missed, residual = Counter(), Counter(), Counter(), Counter()
    for key, original in cases.items():
        state, reviewed, closed = review(original, rows[key], revision, configuration, today)
        states[state] += 1
        if (reviewed or today) > register.calendar(original['triageDue'], 'triage deadline'):
            missed['triage'] += 1
        if (closed or today) > register.calendar(original['due'], 'resolution deadline'):
            missed['resolution'] += 1
        if state in ('retested', 'not_affected'):
            continue
        severity = original['severity']
        residual[severity] += 1
        if state in ('untriaged', 'awaiting_retest', 'failed_retest', 'recheck_due', 'scope_changed'):
            blockers[state] += 1
        if severity in ('critical', 'high'):
            blockers['unresolved_serious_risk'] += 1
        if closed is None and today > register.calendar(original['due'], 'resolution deadline'):
            blockers['overdue'] += 1
        if state in ('recheck_due', 'scope_changed') and today > register.calendar(rows[key]['triage']['recheck'], 'recheck'):
            missed['recheck'] += 1
    return {'scope': 'pinned-intake', 'count': len(cases), 'states': dict(states), 'residual': dict(residual),
            'missed': dict(missed), 'blockers': dict(blockers), 'release_approval': False}


def main(args):
    try:
        folder, revision, configuration, expected = args
        source = private.read_bytes(Path(folder) / 'intake.json')
        require(hashlib.sha256(source).hexdigest() == private.hexadecimal(expected), 'intake digest')
        report = private.decode(source)
        tracking = private.read(Path(folder) / 'response.json')
        require(tracking['intake'] == expected, 'mixed response records')
        result = evaluate(report, tracking, revision, configuration)
    except private.ERRORS:
        print('Invalid or unavailable response evidence.', file=sys.stderr)
        return 1
    print(json.dumps(result, sort_keys=True))
    return 2 if result['blockers'] else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
