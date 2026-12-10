import test from 'node:test';
import assert from 'node:assert/strict';
import { readDeletion, changeDeletion, unknownDeletion } from './deletion.mjs';

const origin = 'https://bff.example.test';
const id = "ordinary!'account";
const userPath = '/bff/api/v1/users/ordinary%21%27account';
const statusUrl = userPath + '/deletion-job';
const proofPath = '/bff/api/v1/users/deletion/antiforgery/token';
const jobId = 'c'.repeat(32);
const accountTag = '"' + 'a'.repeat(64) + '"';
const jobTag = '"' + 'b'.repeat(64) + '"';
const expiry = () => Date.now() + 60_000;
const expiresAt = () => new Date(expiry()).toISOString();
const review = () => ({ kind: 'review', id, userName: 'Legacy Name', enabled: false, tag: accountTag, expires: expiry() });
const job = (state = 'intervention-required') => ({ kind: 'job', jobId, userId: id, state, tag: jobTag, expires: expiry() });
const jobBody = (state = 'pending') => ({ jobId, userId: id, state, expiresAt: expiresAt() });
const receipt = () => ({ jobId, statusUrl, expiresAt: expiresAt() });
function json(body, headers = {}, status = 200) {
  return Response.json(body, { status, headers: { 'Cache-Control': 'no-store', 'X-Content-Type-Options': 'nosniff', ...headers } });
}
async function withTransport(fetch, run) {
  const previous = globalThis.fetch, priorWindow = globalThis.window;
  globalThis.window = { location: { origin } };
  const requests = [];
  globalThis.fetch = request => { requests.push(request); return fetch(request); };
  try { await run(requests, new AbortController().signal); }
  finally { globalThis.fetch = previous; if (priorWindow === undefined) delete globalThis.window; else globalThis.window = priorWindow; }
}
function checkRequest(request, method, path) {
  assert.equal(request.method, method); assert.equal(request.url, origin + path);
  assert.equal(request.credentials, 'same-origin'); assert.equal(request.redirect, 'error'); assert.equal(request.cache, 'no-store');
  assert.equal(request.body, null); assert.equal(request.headers.has('Authorization'), false);
  assert.equal(request.headers.has('Idempotency-Key'), false);
}
const proof = () => json({ requestToken: 'fresh_deletion_proof' });

test('Given_a_known_deletion_target_When_reviewed_Then_the_browser_reads_only_fresh_ordinary_account_fields', async () => {
  const fields = { id, userName: 'Legacy Name', enabled: false, expiresAt: expiresAt() };
  for (const [body, etag, ok] of [[fields, accountTag, true], [{ ...fields, enabled: true }, accountTag, true],
    [{ ...fields, id: 'other' }, accountTag, false], [{ ...fields, email: 'redacted@example.test' }, accountTag, false],
    [{ ...fields, expiresAt: new Date(0).toISOString() }, accountTag, false], [fields, 'W/' + accountTag, false]]) {
    await withTransport(() => json(body, { etag }), async (requests, signal) => {
      const result = await readDeletion(id, 'review', expiry(), signal, null);
      assert.equal(result.kind, ok ? 'review' : 'problem');
      if (ok) assert.deepEqual(result, { ...review(), enabled: body.enabled, expires: Date.parse(fields.expiresAt) });
      assert.equal((await readDeletion('../another', 'review', expiry(), signal, null)).kind, 'problem');
      assert.equal(requests.length, 1); checkRequest(requests[0], 'GET', userPath + '/deletion');
      assert.equal(requests[0].headers.has('If-Match'), false);
    });
  }
});

test('Given_a_confirmed_deletion_or_resumption_When_sent_Then_one_bodyless_write_binds_the_exact_job_or_review_version', async () => {
  for (const original of [review(), job()]) {
    let sends = 0;
    await withTransport(r => r.method === 'GET' ? proof() : json(receipt(), { location: statusUrl }, 202), async (requests, signal) => {
      const result = await changeDeletion(id, original, expiry(), signal, () => sends++);
      assert.equal(result.kind, 'accepted'); assert.equal(result.jobId, jobId); assert.ok(result.expires <= original.expires);
      assert.equal(sends, 1); assert.equal(requests.length, 2); checkRequest(requests[0], 'GET', proofPath);
      checkRequest(requests[1], original.kind === 'review' ? 'DELETE' : 'POST', original.kind === 'review' ? userPath : statusUrl + '/resume');
      assert.equal(requests[1].headers.get('If-Match'), original.tag); assert.equal(requests[1].headers.get('X-CSRF-TOKEN'), 'fresh_deletion_proof');
      assert.equal(requests[0].headers.has('X-CSRF-TOKEN'), false); assert.equal(requests[0].headers.has('If-Match'), false);
    });
  }
});

test('Given_a_lost_or_unbound_deletion_receipt_When_reconciled_Then_only_a_safe_read_of_the_original_job_follows', async () => {
  const accepted = receipt();
  for (const reply of [() => { throw new Error('connection closed'); }, () => new Response(null, { status: 503 }),
    () => json(accepted, { location: 'https://untrusted.example.test/job' }, 202),
    () => json({ ...accepted, statusUrl: '/other' }, { location: statusUrl }, 202),
    () => json({ ...accepted, jobId: 'malformed' }, { location: statusUrl }, 202),
    () => json({ ...accepted, jobId: '0'.repeat(32) }, { location: statusUrl }, 202),
    () => json({ ...accepted, userName: 'extra' }, { location: statusUrl }, 202),
    () => json({ ...accepted, expiresAt: new Date(0).toISOString() }, { location: statusUrl }, 202),
    () => json(accepted, { etag: jobTag, location: statusUrl }, 202)]) {
    await withTransport(r => r.url.endsWith('/token') ? proof() : r.method === 'DELETE' ? reply() : json(jobBody(), { etag: jobTag }), async (requests, signal) => {
      assert.deepEqual(await changeDeletion(id, review(), expiry(), signal, () => {}), unknownDeletion);
      assert.deepEqual(requests.map(r => r.method), ['GET', 'DELETE']);
      const result = await readDeletion(id, unknownDeletion.mode, expiry(), signal, null);
      assert.equal(result.kind, 'job'); assert.equal(result.jobId, jobId); assert.equal(result.state, 'pending');
      assert.equal(requests.length, 3); checkRequest(requests[2], 'GET', statusUrl);
    });
  }
});

test('Given_a_deletion_job_When_status_is_read_Then_only_its_bound_subject_state_and_opaque_identifiers_survive', async () => {
  for (const [data, tag, ok] of [
    ...['pending', 'completed', 'intervention-required'].map(state => [jobBody(state), jobTag, true]),
    [{ ...jobBody(), userId: 'someone-else' }, jobTag, false], [{ ...jobBody(), jobId: '9'.repeat(32) }, jobTag, false],
    [{ ...jobBody(), jobId: '0'.repeat(32) }, jobTag, false], [{ ...jobBody(), state: 'failed-raw-reason' }, jobTag, false], [{ ...jobBody(), email: 'private' }, jobTag, false],
    [{ ...jobBody(), expiresAt: new Date(Date.now() + 600_000).toISOString() }, jobTag, false], [jobBody(), 'W/' + jobTag, false]]) {
    await withTransport(() => json(data, { etag: tag }), async (requests, signal) => {
      const result = await readDeletion(id, 'job', expiry(), signal, jobId);
      if (ok) assert.deepEqual(result, { ...job(data.state), expires: Date.parse(data.expiresAt) }); else assert.equal(result.kind, 'problem');
      assert.equal(requests.length, 1); checkRequest(requests[0], 'GET', statusUrl);
    });
  }
});

test('Given_a_paused_job_When_resumption_is_requested_Then_a_changed_subject_state_or_job_prevents_confirmation', async () => {
  for (const original of [job('pending'), job('completed'), { ...job(), jobId: '0'.repeat(32) }, { ...job(), userId: 'different' }, { ...job(), tag: 'W/' + jobTag }, { ...job(), jobId: 'not-a-job-id' }]) {
    await withTransport(() => proof(), async (requests, signal) => {
      assert.equal((await changeDeletion(id, original, expiry(), signal, () => {})).status, 409); assert.equal(requests.length, 0);
    });
  }
  const paused = job();
  for (const status of [403, 409, 412, 428]) {
    await withTransport(r => r.method === 'GET' ? proof() : new Response(null, { status }), async (requests, signal) => {
      const result = await changeDeletion(id, paused, expiry(), signal, () => {});
      assert.equal(result.kind, 'problem'); assert.equal(result.status, status); assert.equal(result.mode, 'job');
      assert.deepEqual(requests.map(r => r.method), ['GET', 'POST']);
    });
  }
  await withTransport(r => r.method === 'GET' ? proof() : json({ ...receipt(), jobId: '9'.repeat(32) }, { location: statusUrl }, 202), async (requests, signal) => {
    assert.deepEqual(await changeDeletion(id, paused, expiry(), signal, () => {}), unknownDeletion);
    assert.deepEqual(requests.map(r => r.method), ['GET', 'POST']);
  });
});

test('Given_expired_stale_or_denied_deletion_authority_When_confirming_Then_no_write_is_replayed_and_the_review_is_discarded', async () => {
  for (const condition of ['elapsed', 'mismatched', 'expires-during-proof', 'abort-after-proof', 'malformed-proof', 'proof-denied', 400, 401, 403, 404, 409, 412, 428]) {
    const control = new AbortController();
    const clock = Date.now, before = clock();
    try {
      await withTransport(r => {
        if (r.method !== 'GET') return new Response('private failure', { status: condition });
        if (condition === 'abort-after-proof') control.abort();
        if (condition === 'expires-during-proof') Date.now = () => before + 120_000;
        if (condition === 'malformed-proof') return json({ requestToken: 'proof', personal: 'extra' });
        if (condition === 'proof-denied') return new Response(null, { status: 403 });
        return proof();
      }, async requests => {
        const original = condition === 'mismatched' ? { ...review(), id: 'different' } : review();
        const result = await changeDeletion(id, original, condition === 'elapsed' ? 0 : expiry(), control.signal, () => {});
        assert.equal(result.kind, 'problem'); assert.equal(result.mode, condition === 401 ? 'job' : 'review'); assert.doesNotMatch(result.message, /private failure/);
        if (typeof condition === 'number') { assert.equal(result.status, condition); assert.deepEqual(requests.map(r => r.method), ['GET', 'DELETE']); }
        else assert.deepEqual(requests.map(r => r.method), ['elapsed', 'mismatched'].includes(condition) ? [] : ['GET']);
      });
    } finally { Date.now = clock; }
  }
});
