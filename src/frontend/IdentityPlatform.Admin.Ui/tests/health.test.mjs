import test from 'node:test';
import assert from 'node:assert/strict';
import { observed, read, unavailable, empty } from './ConfigurationHealth/client.mjs';

globalThis.window = { location: { origin: 'https://admin.example.test' } };
const applicationId = '63c6bc70-f79e-47d0-b581-75189c143365';
const issue = { reason: 'InvalidTokenLifetime', version: 1, firstSeenAt: 1, openedAt: 2, lastSeenAt: 2, resolvedAt: null, occurrences: 2 };
const row = { applicationId, retired: false, revision: applicationId, completedAt: 3, dueAt: 3603, attempts: 0, leaseUntil: null, issues: [issue] };
const now = Date.now(), expiresAt = new Date(now + 60000).toISOString();
const page = { observedAt: 4, nextCursor: null, expiresAt, items: [row], canEvaluate: false, canReadApplications: true, canReadAudit: true };
const signal = new AbortController().signal;
const reply = (data, status = 200) => new Response(JSON.stringify(data), { status, headers: {
  'content-type': 'application/json', 'cache-control': 'no-store', 'x-content-type-options': 'nosniff'
} });

test('Given a health observation When validating Then reject unsafe and inconsistent rows', () => {
  const valid = (changes, query = {}) => observed({ ...page, ...changes }, query, now);
  assert.ok(valid({}));
  assert.ok(valid({ items: [{ ...row, retired: true, completedAt: null, dueAt: null, revision: empty, issues: [{ ...issue, resolvedAt: 3 }] }] }));
  for (const changes of [{ extra: true }, { canReadAudit: 1 }, { expiresAt: 'invalid' }, { observedAt: -1 }, { items: null },
    { items: [row, row] }, { nextCursor: 'forged' }, { items: Array(11).fill(row) }]) assert.ok(!valid(changes));
  for (const changes of [{ applicationId: empty }, { retired: 0 }, { revision: 'private' }, { completedAt: -1 },
    { attempts: 4 }, { leaseUntil: 4 }, { dueAt: null }, { issues: null }, { issues: Array(6).fill(issue) }])
    assert.ok(!valid({ items: [{ ...row, ...changes }] }));
  for (const bad of [{ version: 0 }, { reason: 'constructor' }, { occurrences: 0 }, { openedAt: 0 }, { lastSeenAt: 0 },
    { resolvedAt: 1 }, { firstSeenAt: -1 }, { extra: 'secret' }])
    assert.ok(!valid({ items: [{ ...row, issues: [{ ...issue, ...bad }] }] }));
  assert.ok(!valid({}, { application: empty }));
  assert.ok(!valid({}, { cursor: applicationId + '..' }));
  const items = Array.from({ length: 10 }, (_, index) => ({ ...row, applicationId: applicationId.slice(0, -1) + index }));
  assert.ok(valid({ items, nextCursor: items.at(-1).applicationId + '.open.' }, { state: 'open' }));
});

test('Given a dashboard read When access changes Then return only validated same-origin observations', async () => {
  globalThis.fetch = async request => {
    assert.equal(request.url, window.location.origin + '/bff/api/v1/configuration-health?application=' + applicationId);
    assert.equal(request.redirect, 'error');
    assert.equal(request.cache, 'no-store');
    assert.equal(request.headers.has('Authorization'), false);
    return reply(page);
  };
  assert.deepEqual(await read({ application: applicationId }, signal), page);
  for (const [status, text] of [[401, /Sign in/], [403, /permission/], [503, /unavailable/]]) {
    globalThis.fetch = async () => reply({}, status);
    assert.match(await read({}, signal), text);
  }
  globalThis.fetch = async () => reply({});
  assert.equal(await read({}, signal), unavailable);
});

import { links, target, clearTarget } from './ConfigurationHealth/investigation.mjs';
test('Given a finding When investigating Then link only allowed records and consume one exact fragment', () => {
  const fragment = '#application=' + applicationId;
  assert.deepEqual(links(page, row), { application: '/applications' + fragment, audit: '/audit' + fragment });
  assert.equal(links(page, { ...row, retired: true }).application, '/retired-applications' + fragment);
  assert.deepEqual(links({ ...page, canReadAudit: false, canReadApplications: false }, row), { application: undefined, audit: undefined });
  assert.equal(target(fragment), applicationId);
  for (const bad of [fragment + '&next=/other', '#other=' + applicationId, '#application=' + empty, '#application=' + applicationId.toUpperCase()])
    assert.equal(target(bad), undefined);
  window.location.pathname = '/audit';
  let call;
  window.history = { replaceState(...args) { call = args; } };
  clearTarget();
  assert.deepEqual(call, [null, '', '/audit']);
});

import { eligible, evaluate, uncertain } from './ConfigurationHealth/evaluation.mjs';
test('Given a confirmed check When sending Then bind one proof to one application and never retry', async () => {
  const writable = { ...page, canEvaluate: true };
  assert.equal(eligible(page, row), false);
  assert.equal(eligible(writable, row), true);
  assert.equal(eligible(writable, { ...row, retired: true }), false);
  assert.equal(eligible(writable, { ...row, leaseUntil: 5 }), false);
  assert.equal(eligible(writable, { ...row, leaseUntil: 4 }), true);
  const end = Date.parse(expiresAt);
  for (const changes of [{ retired: true }, { applicationId: empty }, { revision: 'other' }])
    assert.match(await evaluate({ ...row, ...changes }, end, signal), /expired/);
  assert.match(await evaluate(row, now, signal), /expired/);
  assert.match(await evaluate(row, end, AbortSignal.abort()), /expired/);
  const proof = { requestToken: 'synthetic-proof' };
  for (const [status, value, expected] of [[401, {}, /expired/], [403, {}, /requires/], [404, {}, /available/],
    [409, {}, /progress/], [412, {}, /changed/], [503, {}, /unknown/], [200, { applicationId: empty, expiresAt }, /unknown/],
    [200, { applicationId, expiresAt }, null]]) {
    let sent = 0;
    globalThis.fetch = async request => {
      sent++;
      assert.equal(request.headers.has('Authorization'), false);
      assert.equal(request.credentials, 'same-origin');
      if (sent === 1) {
        assert.equal(request.method, 'GET');
        assert.ok(request.url.endsWith('/applications/antiforgery'));
        return reply(proof);
      }
      assert.equal(request.method, 'POST');
      assert.equal(request.url, window.location.origin + '/bff/api/v1/configuration-health/' + applicationId + '/evaluations');
      assert.equal(request.headers.get('If-Match'), '"' + applicationId + '.' + applicationId + '"');
      assert.equal(request.headers.get('X-CSRF-TOKEN'), proof.requestToken);
      assert.deepEqual(await request.json(), { confirmed: true });
      return reply(value, status);
    };
    const actual = await evaluate(row, end, signal);
    if (expected === null) assert.equal(actual, null);
    else assert.match(actual, expected);
    assert.equal(sent, 2);
  }
  assert.ok(uncertain.includes('unknown'));
});

test('Given missing proof or cancellation When confirming Then never submit an evaluation', async () => {
  for (const [status, data, abort] of [[401, {}, false], [503, {}, false], [200, {}, false],
    [200, { requestToken: 1 }, false], [200, { requestToken: 'bad proof' }, false], [200, { requestToken: 'valid' }, true]]) {
    const operation = new AbortController();
    globalThis.fetch = async request => {
      assert.equal(request.method, 'GET');
      if (abort) operation.abort();
      return reply(data, status);
    };
    assert.match(await evaluate({ ...row, revision: empty }, Date.parse(expiresAt), operation.signal), /expired|verify/);
  }
});
