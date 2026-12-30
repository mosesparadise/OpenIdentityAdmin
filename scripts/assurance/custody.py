"""Reconcile one frozen evidence directory to a separately pinned custody inventory."""
from collections import Counter
from datetime import datetime, timezone
import os
from pathlib import Path
import stat
import sys

from . import private, retention
from .reviews import register, require

INVENTORY = 'custody.json'
MAX_ITEMS = 128
MAX_BYTES = 256 * 1024 * 1024


def contents(folder):
    require(stat.S_IMODE(folder.stat().st_mode) == 0o700, 'directory mode')
    files = set()
    with os.scandir(folder) as entries:
        for entry in entries:
            require(len(files) <= MAX_ITEMS and entry.is_file(follow_symlinks=False), 'unexpected entry')
            require(stat.S_IMODE(entry.stat(follow_symlinks=False).st_mode) in (0o400, 0o600), 'file mode')
            files.add(entry.name)
    return files


def history(item, captured, end, receipts):
    """Walk the recorded reads and handovers in supplied order, including same-day events."""
    owner = private.identity(item['initial'])
    private.hexadecimal(item['log'])
    grants = item['grants']
    require(isinstance(grants, dict), 'access grants')
    windows = {}
    for key, grant in grants.items():
        private.exact(grant, 'kind actor start until approval')
        start = register.calendar(grant['start'], 'access start')
        until = register.calendar(grant['until'], 'access expiry')
        require(grant['kind'] in ('read', 'transfer') and start <= end and start < until, 'access scope')
        require(item['disposal'] is None or until <= end, 'open grant after disposal')
        private.identity(grant['actor'])
        windows[private.identity(key)] = start, until
        private.hexadecimal(grant['approval'])
    events = item['events']
    require(isinstance(events, list), 'access log')
    previous = captured
    for event in events:
        private.exact(event, 'kind custodian actor date grant receipt')
        key = private.identity(event['grant'])
        require(key in grants and event['custodian'] == owner, 'custody chain')
        grant = grants[key]
        actor = private.identity(event['actor'])
        require(grant['actor'] == actor and grant['kind'] == event['kind'], 'access authority')
        start, until = windows[key]
        observed = register.calendar(event['date'], 'access date')
        require(previous <= observed <= end and start <= observed < until, 'access window')
        previous = observed
        receipt = private.hexadecimal(event['receipt'])
        require(receipt != grant['approval'] and receipt not in receipts, 'access evidence')
        receipts.add(receipt)
        if event['kind'] == 'transfer':
            require(actor != owner, 'self-transfer')
            owner = actor
    require(item['custodian'] == owner, 'current custodian')
    return owner


def closure(disposal, custodian, policy, captured, end, receipts):
    """Only check an existing witnessed receipt. No command here can dispose of evidence."""
    private.exact(disposal, 'date authority authorized approval operator witness receipt')
    authority = policy['owner']
    require(disposal['authority'] == authority and disposal['operator'] == custodian, 'disposal parties')
    witness = private.identity(disposal['witness'])
    require(len({witness, authority, custodian}) == 3, 'separate witness')
    authorized = register.calendar(disposal['authorized'], 'authorization')
    decided = register.calendar(policy['decision']['date'], 'schedule decision')
    trigger = register.calendar(policy['trigger'], 'retention trigger')
    require(max(decided, captured) <= authorized <= end and (authorized - trigger).days > policy['days'], 'early authorization')
    for hold in policy['holds']:
        require(register.calendar(hold['release']['date'], 'release') <= authorized, 'unreleased at authorization')
    receipt = private.hexadecimal(disposal['receipt'])
    require(receipt != private.hexadecimal(disposal['approval']) and receipt not in receipts, 'disposal receipt')
    receipts.add(receipt)


def evaluate(folder, record, revision, configuration, today=None):
    today = today or datetime.now(timezone.utc).date()
    private.exact(record, 'schema revision configuration observed items')
    require(type(record['schema']) is int and record['schema'] == 1, 'inventory version')
    private.candidate(record, revision, configuration)
    require(register.calendar(record['observed'], 'observed') == today, 'stale inventory')
    items = record['items']
    require(isinstance(items, dict) and 0 < len(items) <= MAX_ITEMS, 'inventory size')
    expected = {INVENTORY}
    files = contents(folder)
    blockers, states = Counter(), Counter()
    receipts, known, digests = set(), {}, set()
    approvals = set()
    for key, item in items.items():
        name = private.identity(key) + '.evidence'
        private.exact(item, 'sha256 captured initial custodian grants events log schedule disposal')
        digest = private.hexadecimal(item['sha256'])
        require(digest not in digests, 'duplicate evidence')
        digests.add(digest)
        captured = register.calendar(item['captured'], 'capture')
        disposal = item['disposal']
        end = today if disposal is None else register.calendar(disposal['date'], 'disposal')
        require(captured <= end <= today, 'custody dates')
        custodian = history(item, captured, end, receipts)
        policy = item['schedule']
        issues = Counter()
        state, _, _ = retention.schedule(policy, end, issues, known)
        approvals.update(grant['approval'] for grant in item['grants'].values())
        if policy['decision'] is not None:
            approvals.add(policy['decision']['evidence'])
        approvals.update(hold['release']['evidence'] for hold in policy['holds'] if hold['release'] is not None)
        if disposal is None:
            expected.add(name)
            require(name in files and private.digest(folder / name, MAX_BYTES) == digest, 'evidence bytes')
            blockers.update(issues)
            states[state] += 1
        else:
            require(state == 'review' and issues == {'expiry_review_due': 1}, 'unresolved disposal')
            closure(disposal, custodian, policy, captured, end, receipts)
            approvals.add(disposal['approval'])
            states['disposed'] += 1
    require(receipts.isdisjoint(approvals), 'receipt reused as approval')
    require(files == expected == contents(folder), 'inventory mismatch')
    return {'scope': 'pinned-custody', 'count': len(items), 'states': dict(states), 'blockers': dict(blockers),
            'release_approval': False, 'disposal_authorized': False}


def main(args):
    def check(folder, revision, configuration):
        path = Path(folder)
        record = private.pinned(path / INVENTORY, args[3:])
        return evaluate(path, record, revision, configuration)
    return private.run(args[:3], check, loader=lambda folder: folder)


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
