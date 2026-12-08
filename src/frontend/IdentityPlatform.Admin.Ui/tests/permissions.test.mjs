import test from 'node:test';
import assert from 'node:assert/strict';
import { observePermissions, preparePermission, readPermissions, unknownPreparation } from './permissions.mjs';

const id = "role %'!";
const name = 'Auditor';
const base = 'https://workspace.example.test';
const destination = 'https://issuer.example.test:8443/account/administrator/roles/permissions/confirm?Intent=' + 'a'.repeat(32);
const tag = '"' + 'e'.repeat(64) + '"';
const target = base + '/bff/api/v1/roles/role%20%25%27%21/permissions';
const proofRoute = base + '/bff/api/v1/roles/permissions/antiforgery/token';
function review(now, granted = ['audit.read']) {
  return { roleId: id, roleName: name, allowed: ['audit.read', 'users.read'], granted, expiresAt: new Date(now + 60_000).toISOString() };
}
function json(body, status = 200, headers = {}) {
  return Response.json(body, { status, headers: { 'cache-control': 'no-store', 'x-content-type-options': 'nosniff', ...headers } });
}
async function transport(fetch, work) {
  const prior = globalThis.fetch, old = globalThis.window;
  globalThis.window = { location: { origin: base } }; globalThis.fetch = fetch;
  try { await work(); } finally { globalThis.fetch = prior; if (old === undefined) delete globalThis.window; else globalThis.window = old; }
}
function next(view, changes = {}) {
  return { confirmationUrl: destination, expiresAt: new Date(view.expires - 5000).toISOString(), ...changes };
}

test('Given_a_specialist_review_When_observed_Then_empty_grants_and_only_the_exact_bounded_current_role_are_accepted', () => {
  const now = Date.now(), good = review(now);
  assert.deepEqual(observePermissions(id, review(now, []), tag, now).granted, []);
  assert.deepEqual(observePermissions(id, good, tag, now).allowed, good.allowed);
  for (const delta of [
    { roleId: 'other' }, { roleName: 'PlatformAdministrator' }, { roleName: 'Custom' }, { allowed: [] }, { allowed: 'audit.read' },
    { allowed: Array(13).fill('audit.read') }, { allowed: ['a'.repeat(64) + '.read'] }, { allowed: ['audit.read', 'audit.read'] }, { allowed: ['users.read', 'audit.read'] }, { allowed: ['audit/read'] },
    { granted: ['roles.permissions'] }, { granted: null }, { granted: ['audit.read', 'audit.read'] }, { members: [] },
    { expiresAt: new Date(now).toISOString() }, { expiresAt: new Date(now + 300_001).toISOString() }
  ]) assert.equal(observePermissions(id, { ...good, ...delta }, tag, now), null);
  for (const etag of [null, 'W/' + tag, 'unquoted']) assert.equal(observePermissions(id, good, etag, now), null);
});

test('Given_a_known_role_When_permission_review_is_read_Then_only_the_exact_generated_cookie_route_is_used', async () => {
  const now = Date.now(); let calls = 0;
  await transport(async request => {
    calls++; assert.equal(request.url, target); assert.equal(request.method, 'GET');
    assert.equal(request.credentials, 'same-origin'); assert.equal(request.cache, 'no-store'); assert.equal(request.redirect, 'error');
    assert.equal(request.headers.has('Authorization'), false); assert.equal(request.headers.has('If-Match'), false);
    return json(review(now), 200, { ETag: tag });
  }, async () => {
    const signal = new AbortController().signal;
    assert.equal((await readPermissions(id, now + 60_000, signal)).name, name);
    for (const unsuitable of ['.', '..', 'a/b', 'a\\b']) assert.equal(typeof await readPermissions(unsuitable, now + 60_000, signal), 'string');
    assert.equal(calls, 1);
  });
});

test('Given_a_reviewed_permission_When_continued_Then_exactly_one_conditional_prepare_uses_its_dedicated_proof_and_original_direction', async () => {
  for (const [permission, add] of [['audit.read', false], ['users.read', true]]) {
    const now = Date.now(), view = observePermissions(id, review(now), tag, now); let sent = 0; const calls = [];
    await transport(async request => {
      calls.push(request.method); assert.equal(request.credentials, 'same-origin'); assert.equal(request.cache, 'no-store');
      assert.equal(request.headers.has('Authorization'), false); assert.equal(request.redirect, 'error');
      if (request.method === 'GET') { assert.equal(request.url, proofRoute); return json({ requestToken: 'fresh_role_proof' }); }
      assert.equal(request.url, target); assert.equal(request.headers.get('If-Match'), tag); assert.equal(request.headers.get('X-CSRF-TOKEN'), 'fresh_role_proof');
      assert.deepEqual(await request.json(), { permission, add }); return json(next(view), 202);
    }, async () => {
      const signal = new AbortController().signal;
      const result = await preparePermission(view, permission, view.expires, signal, () => sent++);
      assert.equal(result.destination, destination); assert.equal(result.expires, view.expires - 5000);
      assert.equal(typeof await preparePermission(view, 'roles.permissions', view.expires, signal, () => assert.fail()), 'string');
      assert.deepEqual(calls, ['GET', 'PUT']); assert.equal(sent, 1);
    });
  }
});

test('Given_a_prepared_receipt_When_the_issuer_locator_deadline_or_response_is_malformed_Then_navigation_is_withheld', async () => {
  const now = Date.now(), view = observePermissions(id, review(now), tag, now);
  const basePath = 'https://issuer.example.test/account/administrator/roles/permissions/confirm';
  const handle = 'a'.repeat(32);
  const urls = [null, '/relative', 'http://issuer.example.test' + new URL(destination).pathname + '?Intent=' + handle,
    destination.replace('issuer.example', 'user@issuer.example'), destination.replace('/confirm?', '/change?'),
    destination.replace('/confirm?', '/previous/../confirm?'), destination.replace('Intent=', 'intent='),
    destination.replace(handle, handle.toUpperCase()), destination.replace(handle, handle.slice(1)), destination + '#unused',
    destination + '&Intent=' + handle, basePath + '?Intent=%61' + handle.slice(1), basePath + '?Intent=' + handle + '&next=anywhere'];
  const trials = [...urls.map(confirmationUrl => [next(view, { confirmationUrl }), 202, {}]),
    [next(view, { expiresAt: new Date(now - 1).toISOString() }), 202, {}],
    [next(view, { expiresAt: new Date(view.expires + 1).toISOString() }), 202, {}],
    [next(view, { token: 'unexpected' }), 202, {}], [next(view), 200, {}],
    [next(view), 202, { Location: destination }], [next(view), 202, { ETag: tag }]];
  for (const [body, status, headers] of trials) {
    let sent = 0;
    await transport(async request => request.method === 'GET' ? json({ requestToken: 'proof' }) : json(body, status, headers), async () => {
      const result = await preparePermission(view, 'audit.read', view.expires, new AbortController().signal, () => sent++);
      assert.equal(result, unknownPreparation); assert.equal(sent, 1);
    });
  }
});

test('Given_withdrawn_or_stale_role_authority_When_preparing_Then_a_fresh_read_is_required_and_no_mutation_is_replayed', async t => {
  const now = Date.now(), view = observePermissions(id, review(now), tag, now);
  let current = now; t.mock.method(Date, 'now', () => current);
  for (const [condition, expectedCalls] of [['aborted', 1], ['proof-denied', 1], ['malformed-proof', 1], ['expired', 1], ['stale', 2], ['uncertain', 2]]) {
    const controller = new AbortController(); let calls = 0, sent = 0;
    current = now;
    await transport(async request => {
      calls++;
      if (request.method === 'GET') {
        if (condition === 'aborted') controller.abort();
        if (condition === 'expired') current = view.expires;
        if (condition === 'malformed-proof') return json({ requestToken: 'bad proof' });
        return condition === 'proof-denied' ? new Response(null, { status: 403 }) : json({ requestToken: 'proof' });
      }
      return new Response(null, { status: condition === 'stale' ? 412 : 503 });
    }, async () => {
      const result = await preparePermission(view, 'audit.read', view.expires, controller.signal, () => sent++);
      assert.equal(typeof result, 'string'); assert.equal(calls, expectedCalls); assert.equal(sent, expectedCalls - 1);
      if (condition === 'stale') assert.match(result, /changed. Reload/);
      if (condition === 'uncertain') assert.equal(result, unknownPreparation);
    });
  }
});
