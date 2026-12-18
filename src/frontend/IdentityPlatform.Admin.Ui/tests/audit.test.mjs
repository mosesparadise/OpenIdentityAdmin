import test from 'node:test';
import assert from 'node:assert/strict';
import { read, identifier, signIn } from './Audit/client.mjs';
import { counts, matching, reportQuery, serialize, download } from './Audit/report.mjs';

const actor = 'bc5871de-9904-47c0-9325-ffb93ba5bc20', target = '0ad22fd6-62c7-4ad5-8146-f3f67a189ab9';
const from = '2026-12-01T00:00:00Z', until = '2026-12-08T00:00:00Z';
const first = { occurredAt: '2026-12-07T15:00:00Z', action: 'UserCreated', outcome: 'Accepted',
  actorType: 'User', actorId: actor, targetType: 'User', targetId: target,
  correlation: 'A'.repeat(64), relatedCorrelation: 'B'.repeat(64) };
const second = { ...first, occurredAt: from, action: 'UserProfileUpdated', outcome: 'accepted', actorType: 'Visitor',
  actorId: null, targetType: 'Registration', targetId: null, correlation: first.relatedCorrelation, relatedCorrelation: null };
const third = { ...first, correlation: 'F'.repeat(64), relatedCorrelation: null };
const page = (items = [first, third, second]) => ({ from, until, items, pageSize: 100, nextCursor: null,
  expiresAt: new Date(Date.now() + 60000).toISOString() });
const query = reportQuery({}, page());
const cursor = '1.2.1.' + 'a'.repeat(32) + '.' + 'B'.repeat(64);
const origin = 'https://admin.example.invalid';
globalThis.window = { location: { origin }, setTimeout: callback => callback() };
const signal = new AbortController().signal;
function respond(body, status = 200) {
  globalThis.fetch = async () => new Response(JSON.stringify(body), { status,
    headers: { 'content-type': 'application/json', 'cache-control': 'no-store', 'x-content-type-options': 'nosniff' } });
}

test('Given a later audit page, a report freezes the applied filters without a cursor', async () => {
  const filters = { actor, target, action: first.action, outcome: first.outcome };
  const fixed = reportQuery({ ...filters, cursor, pageSize: 25 }, { ...page(), until: until.replace('Z', '+00:00') });
  assert.deepEqual(fixed, { ...filters, pageSize: 100, from, until });
  const full = { ...page(Array(100).fill(first)), nextCursor: cursor };
  respond(full);
  const fetch = globalThis.fetch;
  globalThis.fetch = request => {
    const url = new URL(request.url);
    assert.equal(url.origin + url.pathname, origin + '/bff/api/v1/audit-events');
    assert.deepEqual(Object.fromEntries(url.searchParams), { ...fixed, pageSize: '100' });
    assert.equal(request.credentials, 'same-origin');
    assert.equal(request.redirect, 'error');
    assert.equal(request.cache, 'no-store');
    return fetch(request);
  };
  assert.deepEqual(await read(fixed, signal), full);
  assert.equal(JSON.parse(serialize(full, 'json')).truncated, true);
  respond({ ...page(), pageSize: 25 });
  assert.equal((await read({}, signal)).pageSize, 25);
  assert.equal(typeof await read(query, signal), 'string');
  assert.equal(identifier('00000000-0000-0000-0000-000000000000'), false);
});

test('Given case-distinct outcomes and linked operations, diagnostics select exact matches in journal order', () => {
  const { items } = page();
  assert.deepEqual(counts(items, 'day'), [['2026-12-01', 1], ['2026-12-07', 2]]);
  assert.deepEqual(counts(items, 'outcome'), [['Accepted', 2], ['accepted', 1]]);
  assert.equal(counts([first, second], 'action').length, 2);
  assert.deepEqual(matching(items, { by: 'reference', value: second.correlation }), [first, second]);
  assert.deepEqual(matching(items, { by: 'day', value: '2026-12-07' }), [first, third]);
  assert.deepEqual(matching(items, { by: 'outcome', value: 'accepted' }), [second]);
  assert.deepEqual(matching(items, { by: 'action', value: 'other' }), []);
});

test('Given a selection, both file formats omit private fields and prevent spreadsheet execution', () => {
  const reviewed = { ...page([{ ...first, raw: 'private-canary' }, second]), nextCursor: cursor };
  const subset = { by: 'action', value: first.action };
  const json = serialize(reviewed, 'json', subset);
  assert.deepEqual(JSON.parse(json), { from, until, sampleSize: 2, truncated: true, events: [first] });
  const csv = serialize(reviewed, 'csv');
  assert.equal(csv.split('\r\n').length, 4);
  assert.ok(csv.includes('"Visitor","","Registration",""'));
  assert.doesNotMatch(csv, /private-canary|nextCursor|expiresAt/u);
  assert.throws(() => serialize(page([]), 'json'));
  assert.ok(serialize(page([{ ...first, action: 'a"b' }]), 'csv').includes('"a""b"'));
  for (const text of ['=1', '+1', '-1', '@SUM', '  =1', '\t=1', 'x\n=1']) {
    assert.throws(() => serialize(page([{ ...first, action: text }]), 'csv'));
  }
});

test('Given malformed, private or mismatched projections, the browser rejects the entire report', async () => {
  const invalid = [null, { ...page(), extra: 'secret' }, page([null]), page([second, first]), page(Array(101).fill(first)),
    { ...page(), nextCursor: cursor }, { ...page(), pageSize: 101 }, { ...page(), from: until },
    { ...page(), expiresAt: new Date(Date.now() - 1000).toISOString() }, { ...page(), expiresAt: new Date(Date.now() + 600000).toISOString() },
    { ...page(), from: '2026-12-02T00:00:00Z' }, { ...page(), until: '2026-12-09T00:00:00Z' }];
  for (const mutation of [{ actorType: 'Visitor' }, { actorId: 'unknown' }, { targetType: 'Registration' },
    { targetType: 'local-session-digest' }, { outcome: '=1' }, { action: 'secret' }, { raw: 1 },
    { relatedCorrelation: actor }, { correlation: target }, { occurredAt: until }, { occurredAt: '2026-12-07T14:01:00.1Z' }]) {
    invalid.push(page([{ ...first, ...mutation }]));
  }
  for (const value of invalid) {
    respond(value);
    assert.equal(await read(query, signal), 'Audit history is unavailable.');
  }
  respond(page([first]));
  for (const filter of [{ actor: target }, { target: actor }, { action: second.action }, { outcome: second.outcome }]) {
    assert.equal(typeof await read({ ...query, ...filter }, signal), 'string');
  }
  respond(page([{ ...second, actorType: 'account', targetType: 'withheld', action: 'withheld', outcome: 'withheld' }]));
  assert.equal((await read(query, signal)).items.length, 1);
});

test('Given denial, expiry, cancellation or changed data, a download never creates a file', async () => {
  const reviewed = page();
  const save = (abort = signal, deadline = Date.now() + 30000) => download(reviewed, query, undefined, 'json', deadline, abort);
  for (const status of [400, 401, 403, 503]) {
    respond('private-canary', status);
    const error = await save();
    assert.equal(typeof error, 'string');
    assert.ok(!error.includes('private-canary'));
    if (status === 401) assert.equal(error, signIn);
  }
  respond(page([first]));
  assert.match(await save(), /changed/);
  const full = page(Array(100).fill(first));
  respond(full);
  assert.match(await download({ ...full, nextCursor: cursor }, query, undefined, 'csv', Date.now() + 30000, signal), /changed/);
  assert.match(await save(signal, Date.now()), /expired/);
  assert.match(await save(AbortSignal.abort()), /expired/);
  respond(page());
  const cancel = new AbortController();
  const pending = save(cancel.signal);
  cancel.abort();
  assert.match(await pending, /expired/);
});

test('Given an unchanged fresh read, dispatch one file and revoke its temporary URL', async () => {
  const reviewed = page(), files = [];
  globalThis.document = { body: { append() {} }, createElement: () => ({
    click() { files.push([this.download, this.href]); }, remove() {}
  }) };
  const revoke = URL.revokeObjectURL, revoked = [];
  URL.revokeObjectURL = url => { revoked.push(url); revoke(url); };
  try {
    for (const format of ['json', 'csv']) {
      respond(page());
      assert.equal(await download(reviewed, query, undefined, format, Date.now() + 30000, signal), undefined);
    }
    assert.deepEqual(files.map(([name]) => name), ['audit-events.json', 'audit-events.csv']);
    assert.deepEqual(revoked, files.map(([, url]) => url));
  } finally { URL.revokeObjectURL = revoke; delete globalThis.document; }
});

test('Given session events, keep journal scope, tick precision and redaction through the report recheck', async () => {
  const row = { ...first, actorId: null, targetId: null, actorType: 'unattributed', targetType: 'browser-session',
    occurredAt: '2026-12-07T15:00:00.0000001+00:00', action: 'BrowserLoginDenied', outcome: 'Committed' };
  const ticket = { ...row, action: 'TicketRenewed', targetType: 'session-ticket', relatedCorrelation: null };
  const full = { ...page(Array(100).fill(row)), nextCursor: cursor.replace('1.2.1.', '1.2.638396640000000001.') };
  const browser = reportQuery({ journal: 'browser', cursor }, full);
  assert.equal(browser.journal, 'browser');
  respond(full);
  assert.deepEqual(await read(browser, signal), full);
  assert.equal(typeof await read(query, signal), 'string');
  for (const wrong of [ticket, { ...row, actorId: actor }, { ...row, targetId: target }, { ...row, outcome: 'Accepted' },
    { ...row, actorType: 'User' }, { ...row, targetType: 'session-ticket' }]) {
    respond(page([wrong]));
    assert.equal(typeof await read(browser, signal), 'string');
  }
  respond(page([row, { ...row, occurredAt: '2026-12-07T15:00:00.0000002Z' }]));
  assert.equal(typeof await read(browser, signal), 'string');
  respond({}, 400);
  assert.doesNotMatch(await read(browser, signal), /IDs/);
  const filter = reportQuery({ journal: 'ticket' }, full);
  respond(page([{ ...ticket, relatedCorrelation: first.correlation }]));
  assert.equal(typeof await read(filter, signal), 'string');
  const reviewed = page([ticket]);
  respond(reviewed);
  const fetch = globalThis.fetch;
  globalThis.fetch = request => {
    assert.equal(new URL(request.url).searchParams.get('journal'), 'ticket');
    return fetch(request);
  };
  const files = [];
  globalThis.document = { createElement: () => ({ click() { files.push(this.download); }, remove() {} }), body: { append() {} } };
  try {
    assert.equal(await download(reviewed, filter, undefined, 'json', Date.now() + 30000, signal), undefined);
    assert.deepEqual(files, ['audit-ticket.json']);
    const json = JSON.parse(serialize(reviewed, 'json', undefined, 'ticket'));
    assert.equal(json.journal, 'ticket');
    assert.equal(json.events[0].occurredAt, row.occurredAt);
  } finally { delete globalThis.document; }
});
