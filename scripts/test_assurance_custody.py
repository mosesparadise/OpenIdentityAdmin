"""Use private disposable copies only. Disposed entries have never had a file in the fixture."""
from contextlib import redirect_stderr, redirect_stdout
from copy import deepcopy
from datetime import date
import hashlib
from io import StringIO
import json
import os
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from assurance import custody
from control_runner import run

DAY = date(2028, 3, 1)
REVISION, CONFIG, BASIS = 'a'*40, 'b'*64, 'c'*64
CANARY = 'restricted-example'
CURRENT, EARLY, LATER = DAY.isoformat(), '2028-01-01', '2028-05-01'
EVENT = dict(kind='transfer', custodian='first', actor='second', date='2028-02-01',
             grant='move', receipt='e'*64)
DISPOSAL = dict(date=CURRENT, authority='owner', authorized='2028-02-29', approval='f'*64,
                operator='second', witness='third', receipt='1'*64)
HOLD = dict(id='hold', issued='2028-01-20', review=LATER, authority='records', release=None)


def sha(data):
    return hashlib.sha256(data).hexdigest()


class CustodyTests(unittest.TestCase):
    def setUp(self):
        root = TemporaryDirectory()
        self.addCleanup(root.cleanup)
        self.root = Path(root.name)
        self.path = self.root / (CANARY + '.evidence')
        self.path.write_bytes(b'restricted content')
        self.path.chmod(0o600)
        self.manifest = self.root / 'custody.json'
        self.manifest.touch(mode=0o600)
        self.policy = dict(owner='owner', basis=BASIS, trigger=EARLY, days=90, expiry='retain',
                           decision=dict(reviewer='reviewer', date=EARLY, review=LATER,
                                         outcome='accepted', evidence='2'*64),
                           holds=[], dependency='clear', **{'class': 'other'})
        self.item = dict(sha256=sha(self.path.read_bytes()), captured=EARLY, initial='first', custodian='second',
                         log='3'*64, events=[deepcopy(EVENT), dict(EVENT, kind='read', custodian='second',
                                                                 actor='reader', grant='view', receipt='4'*64)],
                         grants={'move': dict(kind='transfer', actor='second', start=EARLY, until=CURRENT,
                                              approval='d'*64),
                                 'view': dict(kind='read', actor='reader', start=EARLY, until=CURRENT,
                                              approval='8'*64)},
                         schedule=self.policy, disposal=None)
        self.items = {CANARY: self.item}
        self.record = dict(schema=1, observed=CURRENT, revision=REVISION, configuration=CONFIG, items=self.items)

    def check(self):
        return custody.evaluate(self.root, self.record, REVISION, CONFIG, DAY)

    def invalid(self, source, key, *values):
        original = source[key]
        for value in values:
            with self.subTest(key=key, value=value), self.assertRaises(ValueError):
                source[key] = value
                self.check()
        source[key] = original

    def closed(self):
        copy = deepcopy(self.item)
        copy.update(disposal=deepcopy(DISPOSAL), sha256='5'*64, events=[dict(EVENT, receipt='6'*64)])
        copy['schedule'].update(days=30, expiry='review')
        self.items['past'] = copy
        return copy

    def test_Given_RetainedAndDisposed_When_Reviewed_Then_ReconcileBothWithoutWrites(self):
        self.closed()
        prior = self.path.stat()
        self.assertEqual(dict(scope='pinned-custody', count=2, states={'retain': 1, 'disposed': 1},
                              blockers={}, disposal_authorized=False, release_approval=False), self.check())
        self.assertEqual(self.path.stat().st_mtime_ns, prior.st_mtime_ns)
        self.assertEqual(self.path.read_bytes(), b'restricted content')

    def test_Given_WrongCandidateOrUnboundedInventory_When_Read_Then_Reject(self):
        self.invalid(self.record, 'observed', EARLY, LATER)
        self.invalid(self.record, 'revision', 'f'*40)
        self.invalid(self.record, 'configuration', '0'*64)
        self.invalid(self.record, 'schema', True, 0)
        self.invalid(self.record, 'items', {}, {'../path': self.item}, {str(i): self.item for i in range(129)})
        self.invalid(self.item, 'captured', LATER, '2028-02-30', '2028-02-02')
        self.invalid(self.item, 'log', None, 'missing')

    def test_Given_HistoricalEvents_When_Copied_Then_PreserveOriginalTrigger(self):
        self.policy.update(trigger='2027-05-01', expiry='review')
        self.assertEqual({'expiry_review_due': 1}, self.check()['blockers'])
        past = self.closed()
        past['captured'] = '2028-02-01'
        self.invalid(past['disposal'], 'authorized', '2028-01-31')

    def test_Given_Approvals_When_ReusedForOtherReceipts_Then_RejectInEitherOrder(self):
        past = self.closed()
        self.invalid(past['disposal'], 'receipt', self.item['grants']['view']['approval'])
        self.invalid(self.item['events'][0], 'receipt', past['disposal']['approval'])
        self.invalid(self.item['events'][0], 'receipt', past['schedule']['decision']['evidence'])

    def test_Given_ExecutableOrReadOnlyEvidence_When_Inspected_Then_RequireExactModes(self):
        for path in (self.path, self.manifest):
            path.chmod(0o700)
            with self.assertRaises(ValueError):
                self.check()
            path.chmod(0o400)
            self.assertFalse(self.check()['blockers'])

    def test_Given_SubstitutedOrMissingBytes_When_Compared_Then_Reject(self):
        self.invalid(self.item, 'sha256', '0'*64)
        self.path.write_bytes(b'different')
        with self.assertRaises(ValueError):
            self.check()
        self.path.rename(self.root / 'unexpected')
        with self.assertRaises(ValueError):
            self.check()

    def test_Given_UnlistedOrLinkedObjects_When_Reconciled_Then_Reject(self):
        extra = self.root / '.extra'
        extra.mkdir()
        with self.assertRaises(ValueError):
            self.check()
        extra.rmdir()
        extra.write_bytes(b'other')
        with self.assertRaises(ValueError):
            self.check()
        extra.unlink()
        os.link(self.path, extra)
        with self.assertRaises(ValueError):
            self.check()
        self.path.unlink()
        self.path.symlink_to(extra)
        with self.assertRaises(ValueError):
            self.check()

    def test_Given_WidePermissionsOrOversizedFile_When_Read_Then_Reject(self):
        self.path.chmod(0o644)
        with self.assertRaises(ValueError):
            self.check()
        self.path.chmod(0o600)
        with patch.object(custody, 'MAX_BYTES', 2), self.assertRaises(ValueError):
            self.check()
        self.root.chmod(0o755)
        with self.assertRaises(ValueError):
            self.check()

    def test_Given_BrokenCustodyOrUnauthorizedAccess_When_Replayed_Then_Reject(self):
        move, read = self.item['events']
        self.invalid(move, 'actor', 'first', '?')
        self.invalid(read, 'custodian', 'first')
        view = self.item['grants']['view']
        self.invalid(view, 'until', read['date'])
        self.invalid(view, 'start', CURRENT, '2028-02-02')
        self.invalid(view, 'actor', 'different')
        self.invalid(read, 'grant', 'missing', 'move')
        self.invalid(view, 'kind', 'transfer')
        self.invalid(view, 'approval', 'missing')
        self.invalid(read, 'date', EARLY, LATER)
        self.invalid(read, 'kind', 'publish')
        self.invalid(read, 'receipt', move['receipt'], view['approval'])
        self.invalid(self.item, 'custodian', 'first')
        self.invalid(self.item, 'events', None, [read, move])

    def test_Given_SelfTransferWithMatchingGrant_When_Replayed_Then_Reject(self):
        self.item['events'] = [dict(EVENT, actor='first')]
        self.item['grants']['move']['actor'] = 'first'
        self.item['custodian'] = 'first'
        with self.assertRaisesRegex(ValueError, 'self-transfer'):
            self.check()

    def test_Given_ExpiryOrIncompleteReview_When_Preserved_Then_ReportBlockers(self):
        self.policy.update(days=30, expiry='review')
        self.assertEqual({'expiry_review_due': 1}, self.check()['blockers'])
        self.policy.update(holds=[HOLD], expiry='hold', decision=None)
        self.assertEqual({'pending_decision': 1}, self.check()['blockers'])
        self.assertEqual({'hold': 1}, self.check()['states'])

    def test_Given_HeldOrLinkedEvidence_When_DisposalClaimed_Then_Reject(self):
        policy = self.closed()['schedule']
        for kind, changes in [('hold', dict(holds=[HOLD])), ('preserve', dict(dependency='linked')),
                              ('preserve', dict(dependency='unknown')), ('retain', dict(days=100)),
                              ('review', dict(decision=None))]:
            with self.subTest(kind=kind), self.assertRaises(ValueError):
                self.items['past']['schedule'] = dict(policy, expiry=kind, **changes)
                self.check()

    def test_Given_EarlyDisposalOrConflictedAuthority_When_Compared_Then_Reject(self):
        item = self.closed()
        disposal = item['disposal']
        self.invalid(disposal, 'date', LATER, EARLY, '2028-02-28')
        self.invalid(disposal, 'authorized', EARLY, '2028-01-31')
        self.invalid(disposal, 'authority', 'third')
        self.invalid(item['grants']['view'], 'until', LATER)
        self.invalid(disposal, 'operator', 'first')
        self.invalid(disposal, 'witness', 'owner', 'second')
        self.invalid(disposal, 'receipt', disposal['approval'], item['events'][0]['receipt'])
        self.invalid(item, 'sha256', self.item['sha256'])
        self.invalid(item['schedule']['decision'], 'outcome', 'conditional', 'rejected')
        self.invalid(item['schedule']['decision'], 'date', CURRENT)
        self.invalid(item['schedule']['decision'], 'review', CURRENT)

    def test_Given_AHoldReleasedAfterAuthorization_When_Compared_Then_Reject(self):
        policy = self.closed()['schedule']
        release = dict(authority='records', date='2028-02-15', evidence='7'*64)
        policy['holds'] = [dict(HOLD, release=release)]
        self.assertFalse(self.check()['blockers'])
        self.invalid(release, 'date', CURRENT)

    def test_Given_DisposedFileStillPresent_When_Compared_Then_Reject(self):
        item = self.closed()
        path = self.root / 'past.evidence'
        path.write_bytes(b'left behind')
        item['sha256'] = sha(path.read_bytes())
        with self.assertRaises(ValueError):
            self.check()

    def test_Given_IndependentPin_When_Tampered_Then_ReturnOnlySafeResults(self):
        output = StringIO()
        with redirect_stdout(output), redirect_stderr(output), patch.object(custody, 'datetime') as clock:
            clock.now.return_value.date.return_value = DAY
            args = [str(self.root), REVISION, CONFIG]
            data = json.dumps(self.record).encode()
            self.manifest.write_bytes(data)
            self.assertEqual(0, custody.main(args + [sha(data)]))
            self.assertEqual(1, custody.main(args))
            self.assertEqual(1, custody.main(args + [sha(data)] * 2))
            self.policy.update(decision=None)
            changed = json.dumps(self.record).encode()
            self.manifest.write_bytes(changed)
            self.assertEqual(1, custody.main(args + [sha(data)]))
            self.assertEqual(2, custody.main(args + [sha(changed)]))
            self.manifest.chmod(0o640)
            self.assertEqual(1, custody.main(args + [sha(changed)]))
        for private in (CANARY, 'reader', self.root.name, sha(data), 'restricted content'):
            self.assertNotIn(private, output.getvalue())


if __name__ == '__main__':
    run(16)
