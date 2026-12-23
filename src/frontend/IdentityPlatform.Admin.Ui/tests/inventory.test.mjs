import test from 'node:test';
import assert from 'node:assert/strict';
import { observed, read, unavailable } from './KeyInventory/client.mjs';

globalThis.window = { location: { origin: 'https://admin.example.test' } };
const now = Date.now(), at = Math.floor(now / 1000), day = 86400;
const make = (purpose, index, change = {}, validity = 'Valid') => ({
  certificate: { purpose, role: 'Active', certificateSha256: String(index).repeat(64), keySha256: String(index).repeat(64),
    notBefore: at, notAfter: at + 31 * day, ...change }, validity
});
const items = [make('Signing', 1), make('Encryption', 2, { notAfter: at + 30 * day }, 'Expiring'), make('Wrapping', 3),
  make('Signing', 4, { role: 'Staged', notBefore: at + 1 }, 'NotYetValid'),
  make('Wrapping', 5, { role: 'Retiring', notBefore: -1, notAfter: at }, 'Expired')];
const report = { capturedAt: at, observedAt: at, expiresAt: new Date(now + 60000).toISOString(), items };

test('Given a report When inspecting Then validate roles, timestamps and both public identifiers', () => {
  assert.ok(observed(report, now));
  for (const changes of [{ extra: 1 }, { capturedAt: at + 1 }, { capturedAt: at - 900 }, { observedAt: 1.1 },
    { expiresAt: 'invalid' }, { items: [] }, { items: [...items, items[0]] }])
    assert.equal(observed({ ...report, ...changes }, now), false);
  assert.equal(observed(report, now + 60000), false);
  for (const row of [null, make('constructor', 6), make('Signing', 6), make('Wrapping', 6, { role: 'Staged' }),
    make('Encryption', 6, { role: 'Retiring' }, 'Expired'), make('Signing', 6, { keySha256: 'secret' }),
    make('Signing', 6, { role: 'Other' }), make('Signing', 6, { notAfter: at }), make('Signing', 6, { extra: 0 })])
    assert.equal(observed({ ...report, items: [...items, row] }, now), false);
});

test('Given a session When reading Then use the local protected route and handle denied or unavailable results', async () => {
  const signal = new AbortController().signal;
  for (const [status, value, expected] of [[200, report, report], [401, {}, /Sign in/], [403, {}, /permission/],
    [503, {}, unavailable], [200, {}, unavailable]]) {
    globalThis.fetch = async request => {
      assert.equal(request.url, window.location.origin + '/bff/api/v1/key-inventory');
      assert.equal(request.cache, 'no-store');
      assert.equal(request.redirect, 'error');
      assert.equal(request.headers.has('Authorization'), false);
      return new Response(JSON.stringify(value), { status, headers: {
        'content-type': 'application/json', 'cache-control': 'no-store', 'x-content-type-options': 'nosniff'
      } });
    };
    const result = await read(signal);
    if (expected instanceof RegExp) assert.match(result, expected);
    else assert.deepEqual(result, expected);
  }
});

import { alerts, all, matching } from './KeyInventory/investigation.mjs';
test('Given an overlap When filtering Then keep purpose, configured role and validity independent', () => {
  assert.deepEqual(matching(items, all), items);
  assert.deepEqual(matching(items, { ...all, purpose: 'Signing' }), [items[0], items[3]]);
  assert.deepEqual(matching(items, { ...all, role: 'Active' }), items.slice(0, 3));
  assert.deepEqual(matching(items, { ...all, validity: 'Expired' }), [items[4]]);
  assert.deepEqual(matching(items, { role: 'Retiring', purpose: 'Wrapping', validity: 'Valid' }), []);
});

test('Given expiry alerts When reviewing Then distinguish active risk from historical retention', () => {
  const summary = alerts(items, at);
  assert.equal(summary.expired, 1);
  assert.equal(summary.expiring, 1);
  const staged = make("Signing", 6, { role: "Staged", notBefore: at + 1, notAfter: at + day }, "NotYetValid");
  assert.equal(alerts([staged], at).expiring, 1);
  assert.deepEqual(matching([staged], { ...all, validity: 'Expiring' }), []);
  assert.deepEqual(matching([staged], { ...all, validity: 'NotYetValid' }), [staged]);
  assert.equal(alerts([staged], at + day).expiring, 0);
  assert.match(summary.guidance, /active certificates/);
  assert.match(alerts([items[4]], at).guidance, /retention/);
  assert.match(alerts([items[0]], at).guidance, /No expiry alerts/);
});
