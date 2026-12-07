import test from 'node:test';
import assert from 'node:assert/strict';
import { addressableUser, observeProfile, validateProfile } from './profile.mjs';
import { ProfileController } from './profileController.mjs';
import { profileClient } from './profile-client.mjs';

const now = Date.UTC(2026, 0, 1);
const tag = '"' + 'a'.repeat(64) + '"';
const input = { userName: 'New.user+name', email: null };
const details = { id: 'antiforgery', ...input, enabled: true, expiresAt: new Date(now + 60_000).toISOString() };
const result = { status: 200, value: details, etag: tag };
function editing(id, overrides = {}) {
  const states = [], saved = [], writes = [];
  let clock = now;
  const api = {
    read: async () => result, proof: async () => ({ status: 200, value: { requestToken: 'fresh_proof' } }),
    create: async (...args) => { writes.push(args); return { ...result, status: 201 }; },
    update: async (...args) => { writes.push(args); return { ...result, etag: '"' + 'b'.repeat(64) + '"' }; },
    ...overrides
  };
  const owner = new ProfileController(id, now + 90_000, api, value => states.push(value), value => saved.push(value), () => clock);
  return { owner, saved, writes, state: () => states.at(-1), advance: ms => { clock += ms; } };
}
test('Given_a_user_profile_When_validated_Then_legacy_names_and_opaque_ids_are_preserved_and_only_bounded_fields_are_retained', () => {
  for (const id of ['.', '..', 'a/b', 'a\\b', ' padded', '\u0000id', 'x'.repeat(451)]) assert.equal(addressableUser(id), false);
  for (const id of ['antiforgery', "a%'()!", '😀']) assert.equal(addressableUser(id), true);
  assert.deepEqual(validateProfile({ ...input, email: 'dev@example.test' }), {});
  assert.deepEqual(validateProfile({ ...input, email: '' }), {});
  for (const userName of ['', 'a'.repeat(257), 'name/other']) assert.ok(validateProfile({ userName, email: '' }).userName);
  for (const email of ['x', 'd oma@in', 'person<a@b>', 'x'.repeat(257)]) assert.ok(validateProfile({ ...input, email }).email);
  const legacy = { ...details, userName: 'legacy %', enabled: false, email: 'old@example.test' };
  assert.deepEqual(observeProfile({ ...result, value: legacy }, details.id, now), {
    id: details.id, userName: legacy.userName, enabled: false, email: legacy.email, expires: now + 60_000, etag: tag
  });
  for (const value of [null, { ...details, extra: 1 }, { ...details, id: '/' }, { ...details, id: 'other' },
    { ...details, userName: ' bad' }, { ...details, email: '' }, { ...details, enabled: 1 },
    ...[now, now + 300_001].map(time => ({ ...details, expiresAt: new Date(time).toISOString() }))]) {
    assert.equal(observeProfile({ ...result, value }, details.id, now), null);
  }
  for (const etag of [null, 'W/' + tag, '"' + 'A'.repeat(64) + '"']) assert.equal(observeProfile({ ...result, etag }, null, now), null);
});

test('Given_an_ordinary_user_When_created_or_edited_Then_only_one_proved_write_is_issued_and_confirmed', async () => {
  for (const id of [null, details.id]) {
    const { owner, state, saved, writes } = editing(id);
    try {
      await owner.open();
      assert.equal(state().kind, 'form');
      const first = owner.save(input);
      await owner.save(input);
      await owner.open();
      await first;
      assert.deepEqual(saved, [id ? 'User updated.' : 'User created.']);
      assert.equal(writes.length, 1);
      assert.deepEqual(writes[0].slice(0, -1), id ? [id, tag, input, 'fresh_proof'] : [input, 'fresh_proof']);
      await owner.open();
      assert.equal(owner.checkDeadline(), false);
    } finally { owner.dispose(); }
  }
});

test('Given_failed_user_reads_or_writes_When_observed_Then_denials_conflicts_and_unknown_outcomes_clear_the_draft', async () => {
  for (const [status, reason] of [[400, 'invalid'], [401, 'expired'], [403, 'forbidden'], [404, 'missing'], [409, 'conflict'], [412, 'stale'], [428, 'stale'], [503, 'unknown']]) {
    const { owner, state, saved } = editing(details.id, { update: async () => ({ status }) });
    try {
      await owner.open(); await owner.save(input);
      assert.deepEqual(state(), { kind: 'problem', reason });
      assert.deepEqual(saved, []);
      assert.equal(owner.checkDeadline(), false);
      if (reason === 'stale') { await owner.open(); assert.equal(state().kind, 'form'); }
    } finally { owner.dispose(); }
  }
  const raises = async () => { throw new Error('private transport detail'); };
  for (const [overrides, reason] of [
    [{ read: raises }, 'unavailable'], [{ read: async () => ({ status: 409 }) }, 'protected'], [{ read: async () => ({ status: 403 }) }, 'forbidden'],
    [{ read: async () => ({ ...result, etag: null }) }, 'unavailable'],
    [{ proof: raises }, 'unavailable'], [{ proof: async () => ({ status: 403 }) }, 'forbidden'],
    ...[null, { requestToken: {} }, { requestToken: '<invalid>' }].map(value => [{ proof: async () => ({ status: 200, value }) }, 'unavailable']),
    [{ update: raises }, 'unknown'],
    ...[{ etag: tag }, { etag: null }, { value: { ...details, userName: 'other' } }, { value: { ...details, email: 'a@b' } },
      { value: { ...details, enabled: false } }].map(change => [{ update: async () => ({ ...result, etag: '"' + 'b'.repeat(64) + '"', ...change }) }, 'unknown'])
  ]) {
    const { owner, state, saved } = editing(details.id, overrides);
    try {
      await owner.open(); await owner.save(input);
      assert.deepEqual(state(), { kind: 'problem', reason }); assert.deepEqual(saved, []);
    } finally { owner.dispose(); }
  }
});

test('Given_hidden_or_expired_user_editor_When_late_work_completes_Then_no_write_is_replayed_and_no_data_returns', async () => {
  for (const step of ['read', 'proof', 'update']) {
    for (const boundary of ['suspend', 'dispose', 'expire']) {
      const gate = Promise.withResolvers();
      const { owner, state, saved, writes, advance } = editing(details.id, { [step]: () => gate.promise });
      try {
        let task = owner.open();
        if (step !== 'read') { await task; task = owner.save(input); await Promise.resolve(); }
        if (boundary === 'expire') { advance(100_000); owner.checkDeadline(); }
        else owner[boundary]();
        const cleared = state();
        if (boundary !== 'dispose') assert.deepEqual(cleared, { kind: 'problem', reason: step === 'update' ? 'unknown' : boundary === 'expire' ? 'expired' : 'cleared' });
        gate.resolve(step === 'proof' ? { status: 200, value: { requestToken: 'late' } } : result);
        await task;
        assert.deepEqual(state(), cleared); assert.deepEqual(saved, []); assert.deepEqual(writes, []);
      } finally { owner.dispose(); }
    }
  }
  const { owner, state, advance } = editing(null);
  advance(100_000);
  await owner.open(); assert.equal(state().reason, 'expired'); owner.dispose();
});

test('Given_a_profile_observation_When_its_original_deadline_elapses_Then_the_editor_erases_fields_without_polling', async t => {
  t.mock.timers.enable({ apis: ['setTimeout'] });
  const { owner, state, advance } = editing(details.id);
  try {
    await owner.open();
    t.mock.timers.tick(60_000);
    assert.equal(state().kind, 'form');
    advance(60_000);
    t.mock.timers.tick(60_000);
    assert.deepEqual(state(), { kind: 'problem', reason: 'expired' });
  } finally { owner.dispose(); }
});

test('Given_a_user_mutation_When_issued_Then_generated_cookie_routes_bind_the_original_version_and_fresh_proof', async () => {
  const original = globalThis.fetch;
  const origin = 'https://bff.example.test';
  globalThis.window = { location: { origin } };
  const requests = [];
  globalThis.fetch = async request => {
    requests.push(request.clone());
    return new Response(JSON.stringify(request.url.endsWith('/token') ? { requestToken: 'proof' } : details), {
      status: request.method === 'POST' ? 201 : 200, headers: { 'content-type': 'application/json', 'cache-control': 'no-store', 'x-content-type-options': 'nosniff', etag: tag }
    });
  };
  try {
    const api = profileClient(), signal = new AbortController().signal;
    const id = "account %'()!";
    const proof = await api.proof(signal);
    assert.equal(proof.value.requestToken, 'proof');
    assert.equal((await api.read(id, signal)).etag, tag);
    await api.create(input, 'proof', signal); await api.update(id, tag, input, 'proof', signal);
    await assert.rejects(api.read('..', signal)); await assert.rejects(api.update('/', tag, input, 'proof', signal));
    const path = '/bff/api/v1/users', segment = '/account%20%25%27%28%29%21';
    assert.deepEqual(requests.map(r => [r.method, new URL(r.url).pathname]), [['GET', path + '/antiforgery/token'], ['GET', path + segment], ['POST', path], ['PUT', path + segment]]);
    for (const request of requests) {
      assert.equal(new URL(request.url).origin, origin); assert.equal(request.credentials, 'same-origin');
      assert.equal(request.redirect, 'error'); assert.equal(request.cache, 'no-store'); assert.equal(request.headers.has('authorization'), false);
      if (request.method !== 'GET') { assert.deepEqual(await request.json(), input); assert.equal(request.headers.get('x-csrf-token'), 'proof'); }
    }
    assert.equal(requests[3].headers.get('if-match'), tag); assert.equal(requests[2].headers.has('if-match'), false);
  } finally { globalThis.fetch = original; delete globalThis.window; }
});

test('Given_membership_data_When_a_target_version_or_role_is_invalid_Then_the_entire_view_is_rejected', async () => {
  const { observeMembership } = await import('./membership.mjs');
  const now = Date.now(), expiresAt = new Date(now + 60_000).toISOString(), tag = '"' + 'a'.repeat(64) + '"';
  const role = { id: 'a', name: 'Legacy ' }, valid = { userId: 'user', roles: [role], expiresAt };
  assert.equal(observeMembership('user', valid, tag, now).roles[0].name, 'Legacy ');
  for (const data of [{ ...valid, userId: 'other' }, { ...valid, roles: [role, role] }, { ...valid, roles: [{ ...role, claims: [] }] },
    { ...valid, roles: [{ ...role, id: 'b' }, role] }, { ...valid, roles: Array(65).fill(role) }, { ...valid, extra: true },
    { ...valid, expiresAt: new Date(now).toISOString() }, { ...valid, expiresAt: new Date(now + 300_001).toISOString() }])
    assert.equal(observeMembership('user', data, tag, now), null);
  assert.equal(observeMembership('user', valid, 'weak', now), null);
});

test('Given_a_conditional_membership_write_When_the_receipt_arrives_Then_it_must_preserve_prior_roles_and_add_the_exact_requested_role', async () => {
  const { loadMembership, unknownOutcome } = await import('./membership.mjs');
  const expires = Date.now() + 60_000, original = { roles: [{ id: 'A', name: 'First' }], expires, tag: '"' + 'a'.repeat(64) + '"' };
  const role = { id: 'B', name: 'Second' }, origin = 'https://bff.example.test', id = "legacy!'user";
  const prior = globalThis.fetch; globalThis.window = { location: { origin } };
  try {
    for (const [roles, expected] of [[[...original.roles, role], true], [[role], false], [[...original.roles, { ...role, id: 'C' }], false]]) {
      const methods = [];
      globalThis.fetch = async request => {
        methods.push(request.method);
        const headers = { 'Cache-Control': 'no-store', 'X-Content-Type-Options': 'nosniff', etag: '"' + 'b'.repeat(64) + '"' };
        if (request.method === 'GET') {
          assert.equal(request.url, origin + '/bff/api/v1/users/antiforgery/token');
          return Response.json({ requestToken: 'proof' }, { headers });
        }
        assert.equal(request.url, origin + '/bff/api/v1/users/legacy%21%27user/roles');
        assert.equal(request.headers.get('If-Match'), original.tag);
        assert.equal(request.headers.get('X-CSRF-TOKEN'), 'proof');
        assert.deepEqual(await request.json(), { roleId: 'B' });
        return Response.json({ userId: id, roles, expiresAt: new Date(expires).toISOString() }, { headers });
      };
      let sends = 0;
      const result = await loadMembership(id, expires, new AbortController().signal, { original, roleId: 'B', onSend: () => sends++ });
      assert.deepEqual(methods, ['GET', 'POST']); assert.equal(sends, 1);
      if (expected) assert.deepEqual(result.roles, roles); else assert.equal(result, unknownOutcome);
    }
  } finally { globalThis.fetch = prior; delete globalThis.window; }
});

test('Given_original_membership_authority_When_proof_outlives_the_view_Then_no_role_is_assigned', async () => {
  const { loadMembership } = await import('./membership.mjs');
  const now = Date.now, prior = globalThis.fetch, expires = now() + 60_000;
  globalThis.window = { location: { origin: 'https://bff.example.test' } };
  try {
    globalThis.fetch = async () => {
      Date.now = () => expires;
      return Response.json({ requestToken: 'proof' }, { headers: { 'Cache-Control': 'no-store', 'X-Content-Type-Options': 'nosniff' } });
    };
    const original = { roles: [], tag: '"' + 'a'.repeat(64) + '"', expires };
    const result = await loadMembership('user', expires, new AbortController().signal, { original, roleId: 'B', onSend: () => assert.fail() });
    assert.match(result, /Sign in/);
  } finally { Date.now = now; globalThis.fetch = prior; delete globalThis.window; }
});

test('Given_a_reviewed_role_removal_When_the_result_is_uncertain_Then_the_browser_requires_an_exact_subtraction_and_never_replays', async () => {
  const { loadMembership, unknownOutcome } = await import('./membership.mjs');
  const expires = Date.now() + 60_000, survivor = { id: 'A', name: 'Legacy ' }, selected = { id: '../roles/%2F/é', name: 'Endpoint' };
  const oldTag = '"' + 'a'.repeat(64) + '"', newTag = '"' + 'b'.repeat(64) + '"';
  const original = { roles: [selected, survivor], expires, tag: oldTag };
  const origin = 'https://bff.example.test', prior = globalThis.fetch;
  globalThis.window = { location: { origin } };
  try {
    for (const [roles, tag, accepted] of [
      [[survivor], newTag, true], [[survivor], oldTag, false], [[], newTag, false],
      [[{ ...survivor, name: 'Legacy' }], newTag, false], [[selected], newTag, false], [original.roles, newTag, false]
    ]) {
      const methods = [];
      globalThis.fetch = async request => {
        methods.push(request.method);
        const headers = { 'Cache-Control': 'no-store', 'X-Content-Type-Options': 'nosniff', etag: tag };
        if (request.method === 'GET') return Response.json({ requestToken: 'proof' }, { headers });
        assert.equal(request.url, origin + '/bff/api/v1/users/user/roles/removals');
        assert.equal(request.headers.get('If-Match'), oldTag);
        assert.equal(request.headers.get('X-CSRF-TOKEN'), 'proof');
        assert.deepEqual(await request.json(), { roleId: selected.id });
        return Response.json({ userId: 'user', roles, expiresAt: new Date(expires).toISOString() }, { headers });
      };
      let dispatches = 0;
      const result = await loadMembership('user', expires, new AbortController().signal,
        { remove: true, original, roleId: selected.id, onSend: () => dispatches++ });
      assert.deepEqual(methods, ['GET', 'POST']); assert.equal(dispatches, 1);
      if (accepted) assert.deepEqual(result.roles, [survivor]); else assert.equal(result, unknownOutcome);
    }
  } finally { globalThis.fetch = prior; delete globalThis.window; }
});

test('Given_a_reviewed_disablement_When_the_receipt_arrives_Then_only_a_new_disabled_status_confirms_the_single_write', async () => {
  const { accountStatus, unknownOutcome } = await import('./disablement.mjs');
  const id = "legacy!'user", userName = 'Casey', expires = Date.now() + 60_000;
  const original = { userName, enabled: true, expires, tag: '"' + 'a'.repeat(64) + '"' };
  const next = '"' + 'b'.repeat(64) + '"', data = { id, userName, enabled: false, expiresAt: new Date(expires).toISOString() };
  const origin = 'https://bff.example.test', prior = globalThis.fetch;
  globalThis.window = { location: { origin } };
  try {
    for (const [body, tag, accepted] of [[data, next, true], [data, original.tag, false], [{ ...data, enabled: true }, next, false],
      [{ ...data, id: 'other' }, next, false], [{ ...data, email: null }, next, false]]) {
      const methods = [];
      globalThis.fetch = async request => {
        methods.push(request.method);
        const headers = { 'Cache-Control': 'no-store', 'X-Content-Type-Options': 'nosniff', etag: tag };
        if (request.method === 'GET') {
          assert.equal(new URL(request.url).pathname, '/bff/api/v1/users/disable/antiforgery/token');
          return Response.json({ requestToken: 'proof' }, { headers });
        }
        assert.equal(request.url, origin + '/bff/api/v1/users/legacy%21%27user/disable');
        assert.equal(request.headers.get('If-Match'), original.tag);
        assert.equal(request.headers.get('X-CSRF-TOKEN'), 'proof');
        assert.deepEqual(await request.json(), { reason: 'offboarding', confirmed: true });
        return Response.json(body, { headers });
      };
      let sends = 0;
      const result = await accountStatus(id, expires, new AbortController().signal, { original, reason: 'offboarding', onSend: () => sends++ });
      assert.equal(sends, 1); assert.deepEqual(methods, ['GET', 'POST']);
      if (accepted) assert.equal(result.enabled, false); else assert.equal(result, unknownOutcome);
    }
  } finally { globalThis.fetch = prior; delete globalThis.window; }
});

test('Given_a_reviewed_unlock_When_the_receipt_arrives_Then_only_a_new_enabled_unlocked_status_confirms_the_single_write', async () => {
  const { accountStatus, unknownUnlock } = await import('./disablement.mjs');
  const id = "legacy!'user", userName = 'Casey', expires = Date.now() + 60_000;
  const original = { userName, enabled: true, locked: true, expires, tag: '"' + 'a'.repeat(64) + '"' };
  const next = '"' + 'b'.repeat(64) + '"', data = { id, userName, enabled: true, locked: false, expiresAt: new Date(expires).toISOString() };
  const origin = 'https://bff.example.test', prior = globalThis.fetch;
  globalThis.window = { location: { origin } };
  try {
    for (const [body, tag, accepted] of [[data, next, true], [data, original.tag, false], [{ ...data, enabled: false }, next, false], [{ ...data, locked: true }, next, false],
      [{ ...data, id: 'other' }, next, false], [{ ...data, email: null }, next, false]]) {
      const methods = [];
      globalThis.fetch = async request => {
        methods.push(request.method);
        const headers = { 'Cache-Control': 'no-store', 'X-Content-Type-Options': 'nosniff', etag: tag };
        if (request.method === 'GET') {
          assert.equal(new URL(request.url).pathname, '/bff/api/v1/users/unlock/antiforgery/token');
          return Response.json({ requestToken: 'proof' }, { headers });
        }
        assert.equal(request.url, origin + '/bff/api/v1/users/legacy%21%27user/unlock');
        assert.equal(request.headers.get('If-Match'), original.tag);
        assert.equal(request.headers.get('X-CSRF-TOKEN'), 'proof');
        assert.deepEqual(await request.json(), { confirmed: true });
        return Response.json(body, { headers });
      };
      let sends = 0;
      const result = await accountStatus(id, expires, new AbortController().signal, { original, onSend: () => sends++ }, "unlock");
      assert.equal(sends, 1); assert.deepEqual(methods, ['GET', 'POST']);
      if (accepted) assert.equal(result.locked, false); else assert.equal(result, unknownUnlock);
    }
  } finally { globalThis.fetch = prior; delete globalThis.window; }
});

test('Given_a_reviewed_recovery_When_the_receipt_arrives_Then_only_the_original_account_version_confirms_the_request', async () => {
  const { accountStatus, unknownRecovery } = await import('./disablement.mjs');
  const id = 'ordinary', expires = Date.now() + 60_000, userName = 'Casey';
  const original = { userName, enabled: true, expires, tag: '"' + 'a'.repeat(64) + '"' };
  const body = { id, userName, enabled: true, expiresAt: new Date(expires).toISOString() };
  const origin = 'https://bff.example.test', prior = globalThis.fetch;
  globalThis.window = { location: { origin } };
  try {
    for (const tag of [original.tag, '"' + 'b'.repeat(64) + '"']) {
      globalThis.fetch = async request => {
        const headers = { 'Cache-Control': 'no-store', 'X-Content-Type-Options': 'nosniff', etag: tag };
        if (request.method === 'GET') {
          assert.equal(request.url, origin + '/bff/api/v1/users/recovery-requests/antiforgery/token');
          return Response.json({ requestToken: 'proof' }, { headers });
        }
        assert.equal(request.url, origin + '/bff/api/v1/users/ordinary/recovery-requests');
        assert.equal(request.headers.get('If-Match'), original.tag);
        assert.equal(request.headers.get('X-CSRF-TOKEN'), 'proof');
        assert.deepEqual(await request.json(), { confirmed: true });
        return Response.json(body, { headers });
      };
      const result = await accountStatus(id, expires, new AbortController().signal, { original, onSend() {} }, 'recover');
      if (tag === original.tag) assert.equal(result.tag, tag);
      else assert.equal(result, unknownRecovery);
    }
  } finally { globalThis.fetch = prior; delete globalThis.window; }
});
