import test from 'node:test';
import assert from 'node:assert/strict';
import { loadClaims, observeClaims, unknownAssignment } from './claims.mjs';

const id = "ordinary!'account";
const options = [{ type: 'department', values: ['Operations', 'Support'] }, { type: 'region', values: ['East'] }];
const first = { type: 'department', value: 'Operations' };
const second = { type: 'department', value: 'Support' };
const tag = '"' + 'a'.repeat(64) + '"', next = '"' + 'b'.repeat(64) + '"';
const origin = 'https://bff.example.test';
function details(now, changes = {}) {
  return { id, userName: 'Legacy Name', options, assignments: [first], decisionExpiresAtUtc: new Date(now + 60_000).toISOString(), ...changes };
}
function response(data, etag = next) {
  return Response.json(data, { headers: { etag, 'Cache-Control': 'no-store', 'X-Content-Type-Options': 'nosniff' } });
}
async function withTransport(fetch, run) {
  const original = globalThis.fetch, prior = globalThis.window;
  globalThis.window = { location: { origin } }; globalThis.fetch = fetch;
  try { await run(); }
  finally { globalThis.fetch = original; if (prior === undefined) delete globalThis.window; else globalThis.window = prior; }
}

test('Given_a_claim_catalogue_When_observed_Then_only_current_distinct_bounded_pairs_are_displayed', () => {
  const now = Date.now(), dto = details(now);
  assert.deepEqual(observeClaims(id, dto, tag, now), { id, userName: dto.userName, options, assignments: [first], tag, expires: now + 60_000 });
  assert.deepEqual(observeClaims(id, details(now, { options: [], assignments: [] }), tag, now).options, []);
  assert.deepEqual(observeClaims(id, details(now, { assignments: [first, second] }), tag, now).assignments, [first, second]);
  for (const invalid of [
    { id: 'other' }, { userName: ' padded ' }, { private: 'unpublished' }, { assignments: [first, first] },
    { assignments: [second, first] }, { assignments: [{ ...first, value: 'withdrawn' }] }, { assignments: [{ ...first, metadata: 1 }] },
    { assignments: Array(129).fill(first) }, { options: [options[1], options[0]] }, { options: Array(17).fill(options[0]) },
    ...[['bad/key', ['Operations']], ['department', []], ['department', ['b', 'a']], ['department', ['a', 'a']],
      ['department', Array(17).fill('a')], ['department', ['x'.repeat(65)]], ['department', [' padded ']]]
      .map(([type, values]) => ({ options: [{ type, values }] })),
    { decisionExpiresAtUtc: new Date(now).toISOString() }, { decisionExpiresAtUtc: new Date(now + 300_001).toISOString() }
  ]) assert.equal(observeClaims(id, { ...dto, ...invalid }, tag, now), null);
  assert.equal(observeClaims(id, dto, 'W/' + tag, now), null);
});

test('Given_an_ordinary_claim_read_When_requested_Then_only_the_exact_known_account_is_fetched', async () => {
  const now = Date.now(); let requests = 0;
  await withTransport(async request => {
    requests++; assert.equal(request.method, 'GET'); assert.equal(request.url, origin + '/bff/api/v1/users/ordinary%21%27account/claims');
    assert.equal(request.credentials, 'same-origin'); assert.equal(request.redirect, 'error'); assert.equal(request.cache, 'no-store');
    assert.equal(request.headers.has('If-Match'), false); assert.equal(request.headers.has('Authorization'), false);
    return response(details(now), tag);
  }, async () => {
    const signal = new AbortController().signal;
    assert.deepEqual((await loadClaims(id, now + 60_000, signal)).assignments, [first]);
    assert.equal(typeof await loadClaims('../other', now + 60_000, signal), 'string'); assert.equal(requests, 1);
  });
});

test('Given_a_reviewed_claim_When_assigned_Then_one_purpose_proved_write_must_return_exactly_the_new_pair', async () => {
  const now = Date.now(), dto = details(now), original = observeClaims(id, dto, tag, now);
  const assigned = { ...dto, assignments: [first, second] };
  for (const [body, etag, ok] of [[assigned, next, true], [assigned, tag, false], [dto, next, false],
    [{ ...assigned, assignments: [second] }, next, false], [{ ...assigned, userName: 'Changed' }, next, false],
    [{ ...assigned, options: options.slice(0, 1) }, next, false],
    [{ ...dto, assignments: [first, { type: 'region', value: 'East' }] }, next, false]]) {
    const requests = []; let writes = 0;
    await withTransport(async request => {
      requests.push(request.method); assert.equal(request.credentials, 'same-origin'); assert.equal(request.cache, 'no-store');
      if (request.method === 'GET') {
        assert.equal(request.url, origin + '/bff/api/v1/users/claims/antiforgery/token');
        return response({ requestToken: 'fresh_claims_proof' });
      }
      assert.equal(request.url, origin + '/bff/api/v1/users/ordinary%21%27account/claims');
      assert.equal(request.headers.get('If-Match'), tag); assert.equal(request.headers.get('X-CSRF-TOKEN'), 'fresh_claims_proof');
      assert.deepEqual(await request.json(), second); return response(body, etag);
    }, async () => {
      const result = await loadClaims(id, original.expires, new AbortController().signal, { original, claim: second, onSend: () => writes++ });
      if (ok) assert.deepEqual(result.assignments, [first, second]); else assert.equal(result, unknownAssignment);
      assert.deepEqual(requests, ['GET', 'POST']); assert.equal(writes, 1);
    });
  }
});

test('Given_stale_or_withdrawn_claim_authority_When_confirmed_Then_the_draft_requires_a_fresh_review', async () => {
  const now = Date.now(), original = observeClaims(id, details(now), tag, now);
  for (const condition of ['not-offered', 'duplicate', 'different-account', 'aborted', 'proof-denied', 'stale', 'uncertain']) {
    const control = new AbortController(); const methods = [];
    await withTransport(async request => {
      methods.push(request.method);
      if (request.method === 'GET') {
        if (condition === 'aborted') control.abort();
        if (condition === 'proof-denied') return new Response(null, { status: 403 });
        return response({ requestToken: 'proof' });
      }
      return new Response(null, { status: condition === 'stale' ? 412 : 503 });
    }, async () => {
      const claim = condition === 'not-offered' ? { ...first, value: 'elsewhere' } : condition === 'duplicate' ? first : second;
      const result = await loadClaims(condition === 'different-account' ? 'other' : id, original.expires, control.signal, { original, claim, onSend() {} });
      assert.equal(typeof result, 'string');
      if (condition === 'stale') assert.match(result, /has changed\. Reload claims/);
      if (condition === 'uncertain') assert.equal(result, unknownAssignment);
      const expected = ['duplicate', 'not-offered', 'different-account'].includes(condition) ? [] :
        ['aborted', 'proof-denied'].includes(condition) ? ['GET'] : ['GET', 'POST'];
      assert.deepEqual(methods, expected);
    });
  }
});
