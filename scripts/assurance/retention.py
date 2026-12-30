"""Check a pinned daily retention review. This module never applies an expiry decision."""
from collections import Counter
from datetime import datetime, timezone
import sys

from . import private
from .reviews import register, require

PROPOSALS = {'platform': 365, 'browser': 365, 'ticket': 365, 'logs': 30, 'ended-sessions': 30}


def hold_status(holds, today, blockers, known):
    """Releasing one hold cannot cancel another. Review dates never release a hold."""
    require(isinstance(holds, list), 'hold inventory')
    seen = set()
    active = False
    for hold in holds:
        private.exact(hold, 'id authority issued review release')
        key = private.identity(hold['id'])
        require(key not in seen, 'duplicate hold')
        seen.add(key)
        if key in known:
            require(known[key] == hold, 'conflicting hold')
            active |= hold['release'] is None
            continue
        known[key] = hold
        authority = private.identity(hold['authority'])
        issued = register.calendar(hold['issued'], 'hold')
        review = register.calendar(hold['review'], 'hold review')
        require(issued <= today and issued < review, 'hold dates')
        release = hold['release']
        if release is None:
            active = True
            if review <= today:
                blockers['hold_review_due'] += 1
        else:
            private.exact(release, 'authority date evidence')
            require(release['authority'] == authority and issued <= register.calendar(
                release['date'], 'release') <= today, 'hold release')
            private.hexadecimal(release['evidence'])
    return active


def schedule(row, today, blockers, known):
    private.exact(row, 'class owner days basis decision trigger holds dependency expiry')
    kind = row['class']
    require(kind in (*PROPOSALS, 'other'), 'schedule class')
    owner = private.identity(row['owner'])
    days = row['days']
    require(type(days) is int and 1 <= days <= 36500, 'period')
    private.hexadecimal(row['basis'])
    decision = row['decision']
    if decision is None:
        blockers['pending_decision'] += 1
    else:
        private.exact(decision, 'reviewer date review outcome evidence')
        require(decision['outcome'] in ('accepted', 'conditional', 'rejected'), 'decision outcome')
        if decision['outcome'] != 'accepted':
            blockers['unresolved_decision'] += 1
        require(private.identity(decision['reviewer']) != owner, 'self-review')
        private.hexadecimal(decision['evidence'])
        decided = register.calendar(decision['date'], 'decision')
        review = register.calendar(decision['review'], 'review')
        require(decided <= today and decided < review, 'decision dates')
        if review <= today:
            blockers['schedule_review_due'] += 1

    trigger = register.calendar(row['trigger'], 'trigger')
    require(trigger <= today, 'future trigger')
    dependency = row['dependency']
    require(dependency in ('clear', 'unknown', 'linked'), 'dependency status')
    if dependency == 'unknown':
        blockers['unknown_dependency'] += 1
    held = hold_status(row['holds'], today, blockers, known)
    elapsed = (today - trigger).days > days
    if held:
        expected = 'hold'
    elif dependency != 'clear':
        expected = 'preserve'
    elif elapsed:
        expected = 'review'
        blockers['expiry_review_due'] += 1
    else:
        expected = 'retain'
    require(row['expiry'] == expected, 'inconsistent expiry decision')
    return expected, days != PROPOSALS.get(kind), elapsed


def evaluate(record, revision, configuration, today=None):
    today = today or datetime.now(timezone.utc).date()
    private.exact(record, 'schema revision configuration observed cohorts')
    require(type(record['schema']) is int and record['schema'] == 1, 'version')
    private.candidate(record, revision, configuration)
    require(register.calendar(record['observed'], 'observation') == today, 'stale inventory')
    rows = record['cohorts']
    require(isinstance(rows, dict), 'inventory')
    covered = set()
    known = {}
    blockers, states = Counter(), Counter()
    custom = elapsed = 0
    for key, row in rows.items():
        private.identity(key)
        state, changed, past = schedule(row, today, blockers, known)
        covered.add(row['class'])
        states[state] += 1
        custom += changed
        elapsed += past
    require(PROPOSALS.keys() <= covered, 'missing required class')
    return {'scope': 'retention-review', 'count': len(rows), 'custom': custom, 'past_period': elapsed,
            'states': dict(states), 'blockers': dict(blockers), 'disposal_authorized': False,
            'release_approval': False}


def main(args):
    return private.run(args[:3], evaluate, lambda path: private.pinned(path, args[3:]))


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
