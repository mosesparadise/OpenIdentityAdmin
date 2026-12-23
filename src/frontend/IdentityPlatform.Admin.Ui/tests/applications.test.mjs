import { test } from 'node:test';
import assert from 'node:assert/strict';
import { observe } from './observation.mjs';
import { CollectionController } from './controller.mjs';
import { readApplications, readRetiredApplications } from './client.mjs';
import { observeRoles } from './roles.mjs';
import { readRoles } from './role-client.mjs';
import { readUsers } from './user-client.mjs';
import { observeUsers } from './users.mjs';

function applicationController(load, publish, clock) {
  return new CollectionController(load, observe, publish, clock);
}

const now = Date.parse('2026-10-29T12:00:00Z');
const query = { search: '', page: 1, pageSize: 25 };
const item = { id: 'opaque', clientId: 'admin', displayName: '<script>literal</script>', clientType: 'confidential' };
const page = { items: [item], page: 1, pageSize: 25, hasNextPage: false, expiresAt: '2026-10-29T12:01:00Z' };
const live = { status: 200, value: page };
const deferred = () => { let resolve, reject; const promise = new Promise((a,b) => { resolve=a; reject=b; }); return { promise,resolve,reject }; };

test('Given_collection_When_observed_Then_only_current_exact_summary_is_retained', () => {
  assert.deepEqual(observe(live, query, now), { kind: 'ready', items: [item], page: 1, pageSize: 25, hasNextPage: false, expires: now + 60_000 });
  assert.equal(observe({ status:200, value:{...page,items:[]} },query,now).kind,'ready');
  assert.equal(observe({ status:200, value:{...page,items:[{...item,displayName:null,clientType:null}]} },query,now).kind,'ready');
  assert.equal(observe(live,query,now+60_000).kind,'expired');
  assert.equal(observe({status:401,value:page},query,now).kind,'expired');
  assert.equal(observe({status:403,value:page},query,now).kind,'forbidden');
  assert.equal(observe({status:503,value:page},query,now).kind,'unavailable');
});

test('Given_malformed_or_oversized_collection_When_observed_Then_all_data_is_rejected', () => {
  for(const value of [null,[],true,{}, {...page,extra:'credential'}, {...page,page:2}, {...page,pageSize:100},
    {...page,hasNextPage:'true'}, {...page,hasNextPage:true}, {...page,items:null}, {...page,items:Array(26).fill(item)},
    {...page,expiresAt:null}, {...page,expiresAt:'2026-02-30T12:00:00Z'}, {...page,expiresAt:'2026-13-01T00:00:00Z'},
    {...page,expiresAt:'2026-10-29T12:06:00Z'}, {...page,expiresAt:'2026-10-29T12:01:00+01:00'},
    {...page,items:[item,item]}, ...[null,[],{}, {...item,extra:'secret'}, {...item,id:''}, {...item,id:'x'.repeat(401)},
      {...item,clientId:''}, {...item,clientId:'x'.repeat(101)}, {...item,displayName:'x'.repeat(201)},
      {...item,clientType:'x'.repeat(51)}, {...item,displayName:undefined}, {...item,clientType:3}].map(value=>({...page,items:[value]}))])
    assert.deepEqual(observe({status:200,value},query,now),{kind:'unavailable'});
  assert.equal(observe(live,{...query,search:'Admin'},now).kind,'unavailable');
  assert.equal(observe(live,{...query,search:'adm'},now).kind,'ready');
  assert.equal(observe({status:200,value:{...page,pageSize:1,hasNextPage:true}},{...query,pageSize:1},now).kind,'ready');
});

test('Given_overlapping_searches_When_old_response_finishes_Then_only_latest_collection_survives', async () => {
  for(const failure of [false,true]) {
    const old=deferred(); let count=0; const states=[]; const signals=[];
    const owner=applicationController((q,s)=>{signals.push(s);return count++===0?old.promise:Promise.resolve(live)},s=>states.push(s),()=>now);
    const pending=owner.check(query); await owner.check(query); assert.equal(signals[0].aborted,true);
    if(failure) old.reject(new Error('private')); else old.resolve({status:401}); await pending;
    assert.equal(states.at(-1).kind,'ready'); owner.dispose();
  }
  const first = deferred();
  const states = [];
  const latest = { ...query, pageSize: 50, search: 'other' };
  const result = { ...page, pageSize: 50, items: [{ ...item, clientId: 'other-client' }] };
  const owner = applicationController(q => q === query ? first.promise : Promise.resolve({ status: 200, value: result }),
    state => states.push(state), () => now);
  const pending = owner.check(query);
  await owner.check(latest);
  first.resolve(live);
  await pending;
  assert.deepEqual(states.at(-1).items, result.items);
  assert.equal(states.at(-1).pageSize, 50);
  owner.dispose();
});

test('Given_failed_read_When_reloaded_Then_previous_collection_is_cleared',async()=>{
  let fail=false;const states=[];const owner=applicationController(async()=>{if(fail)throw new Error('private');return live},s=>states.push(s),()=>now);
  await owner.check(query);fail=true;await owner.check(query);assert.deepEqual(states.slice(-2),[{kind:'loading'},{kind:'unavailable'}]);owner.dispose();
});

test('Given_lifecycle_boundary_When_late_result_arrives_Then_suspended_or_disposed_data_cannot_return',async()=>{
  for(const stop of ['suspend','dispose'])for(const fail of [true,false]){
    const pending=deferred();const states=[];let loads=0;const owner=applicationController(()=>{loads++;return pending.promise},s=>states.push(s),()=>now);
    const read=owner.check(query);owner[stop]();const count=states.length;
    if(fail)pending.reject(new Error('private'));else pending.resolve(live);await read;assert.equal(states.length,count);
    if(stop==='dispose'){await owner.check(query);assert.equal(loads,1);}else{owner.dispose();}
  }
});

test('Given_throttled_timer_When_original_expiry_is_reached_Then_collection_is_erased',async()=>{
  let clock=now;const states=[];const owner=applicationController(async()=>live,s=>states.push(s),()=>clock);
  owner.checkDeadline();await owner.check(query);owner.checkDeadline();assert.equal(states.at(-1).kind,'ready');
  clock+=60_000;owner.checkDeadline();assert.deepEqual(states.at(-1),{kind:'expired'});owner.dispose();
});

test('Given_original_deadline_When_timer_runs_Then_no_refresh_or_poll_occurs',async()=>{
  const original=globalThis.setTimeout;let callback;let clock=now;let reads=0;const states=[];
  globalThis.setTimeout=(fn,delay)=>{callback=fn;assert.equal(delay,60_000);return 1;};
  try{const owner=applicationController(async()=>{reads++;return live},s=>states.push(s),()=>clock);
    await owner.check(query);clock+=60_000;callback();assert.equal(states.at(-1).kind,'expired');assert.equal(reads,1);owner.dispose();
  }finally{globalThis.setTimeout=original;}
});

test('Given_generated_client_When_collection_requested_Then_only_fixed_same_origin_cookie_read_is_sent',async()=>{
  const original=globalThis.fetch;globalThis.window={location:{origin:'https://bff.example.test'}};let request;
  globalThis.fetch=async value=>{request=value;return new Response(JSON.stringify(page),{headers:{'content-type':'application/json'}})};
  try{assert.deepEqual(await readApplications({...query,search:'%_\\'},new AbortController().signal),live);
    const uri=new URL(request.url);assert.equal(uri.origin,window.location.origin);assert.equal(uri.pathname,'/bff/api/v1/applications');assert.equal(uri.searchParams.get('search'),'%_\\');
    assert.equal(request.credentials,'same-origin');assert.equal(request.cache,'no-store');assert.equal(request.redirect,'error');assert.equal(request.headers.has('authorization'),false);
  }finally{globalThis.fetch=original;delete globalThis.window;}
});

test('Given_untrusted_transport_When_error_media_or_size_is_invalid_Then_no_raw_error_body_is_retained',async()=>{
  const original=globalThis.fetch;globalThis.window={location:{origin:'https://bff.example.test'}};
  try{
    for(const status of [401,403,503]){globalThis.fetch=async()=>new Response('private-error',{status});assert.deepEqual(await readApplications(query,new AbortController().signal),{status,value:undefined});}
    for(const response of [new Response('<html>'),new Response('x'.repeat(524289),{headers:{'content-type':'application/json'}}),new Response(null,{headers:{'content-type':'application/json'}})]){
      globalThis.fetch=async()=>response;await assert.rejects(()=>readApplications(query,new AbortController().signal));
    }
    const redirected=new Response('{}');Object.defineProperty(redirected,'redirected',{value:true});globalThis.fetch=async()=>redirected;
    await assert.rejects(()=>readApplications(query,new AbortController().signal));
  }finally{globalThis.fetch=original;delete globalThis.window;}
});

const user = { id: 'ordinary-id', userName: 'Mi.X_eD%', enabled: false };
const userPage = { items: [user], page: 1, pageSize: 25, hasMore: false, expiresAt: page.expiresAt };
const directory = { status: 200, value: userPage };

test('Given_users_When_page_is_read_Then_only_bounded_public_fields_are_retained', () => {
  assert.deepEqual(observeUsers(directory, { ...query, search: 'mi.x_' }, now), {
    kind: 'ready', items: [user], page: 1, pageSize: 25, hasNextPage: false, expires: now + 60_000
  });
  for (const fields of [{ id: '' }, { id: 'a'.repeat(451) }, { userName: 'b'.repeat(257) },
    { userName: ' trailing ' }, { id: 'x\u0080' }, { id: '\uD800' }, { userName: '\u00a0name' }, { userName: null }, { enabled: 1 }, { email: 'private' }]) {
    const value = { ...userPage, items: [{ ...user, ...fields }] };
    assert.deepEqual(observeUsers({ status: 200, value }, query, now), { kind: 'unavailable' });
  }
  assert.equal(observeUsers({ status: 200, value: { ...userPage, items: [{ ...user, userName: '😀user' }] } }, query, now).kind, 'ready');
  assert.equal(observeUsers(live, query, now).kind, 'unavailable');
  assert.equal(observeUsers({ status: 200, value: { ...userPage, items: [user, user] } }, query, now).kind, 'unavailable');
  const one = { ...query, pageSize: 1 };
  assert.equal(observeUsers({ status: 200, value: { ...userPage, hasMore: true, pageSize: 1 } }, one, now).hasNextPage, true);
});

test('Given_role_directory_rows_When_observed_Then_only_bounded_role_identity_and_classification_are_retained', () => {
  const role = { id: 'role-id', name: 'Auditor', reserved: true };
  const read = (items, status = 200) => observeRoles({ status, value: { ...userPage, items } }, query, now);
  assert.deepEqual(read([role]).items, [role]);
  assert.deepEqual(read([{ ...role, name: 'Reports', reserved: false }]).items[0].reserved, false);
  assert.equal(read([{ ...role, name: ' Reports ', reserved: false }]).items[0].name, ' Reports ');
  for (const fields of [{ id: '' }, { name: '  ' }, { reserved: 1 }, { claims: [] }])
    assert.deepEqual(read([{ ...role, ...fields }]), { kind: 'unavailable' });
  assert.deepEqual(read([role, role]), { kind: 'unavailable' });
  assert.deepEqual(read([role], 403), { kind: 'forbidden' });
});

test('Given_displayed_users_When_authority_expires_or_history_suspends_Then_previous_rows_are_cleared', async () => {
  let clock = now;
  let result = directory;
  const states = [];
  const owner = new CollectionController(async () => result, observeUsers, value => states.push(value), () => clock);
  try {
    for (const [status, kind] of [[401, 'expired'], [403, 'forbidden'], [503, 'unavailable']]) {
      result = directory;
      await owner.check(query);
      assert.deepEqual(states.at(-1).items, [user]);
      result = { status, value: userPage };
      await owner.check(query);
      assert.deepEqual(states.slice(-2), [{ kind: 'loading' }, { kind }]);
    }
    result = directory;
    await owner.check(query);
    clock += 60_000;
    owner.checkDeadline();
    assert.deepEqual(states.at(-1), { kind: 'expired' });
    clock = now;
    await owner.check(query);
    owner.suspend();
    assert.deepEqual(states.at(-1), { kind: 'loading' });
  } finally { owner.dispose(); }
});

test('Given_user_and_retired_collections_When_requested_Then_each_uses_its_fixed_cookie_only_route', async () => {
  const original = globalThis.fetch;
  const origin = 'https://bff.example.test';
  const requests = [];
  globalThis.window = { location: { origin } };
  globalThis.fetch = async request => {
    requests.push(request);
    return new Response(JSON.stringify(userPage), { headers: { 'content-type': 'application/json' } });
  };
  try {
    const filter = { search: 'Na_%&', page: 2, pageSize: 50 };
    await readUsers(filter, new AbortController().signal);
    await readRetiredApplications(query, new AbortController().signal);
    await readRoles(filter, new AbortController().signal);
    const [users, retired, roles] = requests.map(request => new URL(request.url));
    assert.equal(roles.pathname, '/bff/api/v1/roles');
    assert.equal(roles.search, users.search);
    assert.equal(users.pathname, '/bff/api/v1/users');
    assert.deepEqual(Object.fromEntries(users.searchParams), { search: filter.search, page: '2', pageSize: '50' });
    assert.equal(retired.pathname, '/bff/api/v1/retired-applications');
    for (const request of requests) {
      assert.equal(new URL(request.url).origin, origin);
      assert.equal(request.credentials, 'same-origin');
      assert.equal(request.cache, 'no-store');
      assert.equal(request.redirect, 'error');
      assert.equal(request.headers.has('authorization'), false);
    }
  } finally { globalThis.fetch = original; delete globalThis.window; }
});

test('Given_directory_views_When_rendered_Then_status_labels_and_rows_are_accessible_and_escaped', async () => {
  const { createElement } = await import('react');
  const { renderToStaticMarkup } = await import('react-dom/server');
  const { UserTable, UsersWorkspace } = await import('./views.mjs');
  const rows = renderToStaticMarkup(createElement(UserTable, { page: 2, onDelete() {}, items: [
    { ...user, userName: '<b>literal</b>' }, { ...user, id: 'enabled-id', enabled: true }, { ...user, id: 'bad/path', userName: 'No route' }
  ] }));
  assert.match(rows, /<caption[^>]*>Users, page 2<\/caption>/);
  for (const column of ['Username', 'User ID', 'Status', 'Delete']) assert.ok(rows.includes(`<th scope="col">${column}</th>`));
  assert.ok(rows.includes('<td>&lt;b&gt;literal&lt;/b&gt;</td>'));
  assert.ok(rows.includes('aria-label="Delete &lt;b&gt;literal&lt;/b&gt;"') && rows.includes('aria-label="Delete Mi.X_eD%"'));
  assert.ok(rows.includes('id="directory-user-enabled-id">enabled-id</td>'));
  assert.ok(rows.includes('aria-describedby="directory-user-enabled-id"'));
  assert.ok(!rows.includes('aria-label="Delete No route"'));
  assert.ok(rows.includes('<td>Disabled</td>') && rows.includes('<td>Enabled</td>'));
  for (const [kind, heading] of [['anonymous', 'Sign in to view users'], ['elapsed', 'Sign in to view users'],
    ['loading', 'Loading users…'], ['unavailable', 'Users are unavailable']]) {
    const markup = renderToStaticMarkup(createElement(UsersWorkspace, { session: { kind }, check: () => {} }));
    assert.ok(markup.includes(heading));
    assert.ok(!markup.includes('<table') && !markup.includes(user.id));
  }
});

test('Given_a_role_submission_When_proof_or_receipt_changes_Then_only_one_matching_creation_is_confirmed', async () => {
  const { createRole, unknownOutcome } = await import('./create-role.mjs');
  const original = globalThis.fetch;
  const origin = 'https://bff.example.test';
  const headers = { 'Content-Type': 'application/json', 'Cache-Control': 'no-store', 'X-Content-Type-Options': 'nosniff' };
  const reply = (body, status) => new Response(JSON.stringify(body), { headers, status });
  globalThis.window = { location: { origin } };
  try {
    const expires = Date.now() + 60_000;
    const receipt = { name: 'Reports', id: 'r1', expiresAt: new Date(expires).toISOString() };
    for (const [proof, result, status, expected, count] of [
      ['proof', receipt, 201, null, 2], ['proof', { ...receipt, name: 'Other' }, 201, unknownOutcome, 2],
      ['proof', { ...receipt, claims: [] }, 201, unknownOutcome, 2], ['proof', {}, 503, unknownOutcome, 2],
      ['proof', {}, 401, 'Your session has expired. Check the role directory after signing in before submitting again.', 2],
      ['proof', {}, 409, 'The name is already in use or the role catalogue is full.', 2],
      ['bad proof', receipt, 201, 'The role service is unavailable. Open the form again to retry.', 1]
    ]) {
      const requests = [];
      let sends = 0;
      globalThis.fetch = async request => {
        requests.push(request);
        assert.equal(request.credentials, 'same-origin');
        if (request.method === 'GET') {
          assert.equal(request.url, origin + '/bff/api/v1/roles/antiforgery/token');
          return reply({ requestToken: proof }, 200);
        }
        assert.equal(request.url, origin + '/bff/api/v1/roles');
        assert.equal(request.headers.get('X-CSRF-TOKEN'), proof);
        assert.deepEqual(await request.json(), { name: 'Reports' });
        return reply(result, status);
      };
      assert.equal(await createRole('Reports', expires, new AbortController().signal, () => sends++), expected);
      assert.equal(requests.length, count);
      assert.equal(sends, count - 1);
    }
  } finally { globalThis.fetch = original; delete globalThis.window; }
});

test('Given_an_expired_role_form_When_proof_arrives_Then_no_mutation_is_sent', async () => {
  const { createRole } = await import('./create-role.mjs');
  const original = globalThis.fetch;
  globalThis.window = { location: { origin: 'https://bff.example.test' } };
  const owner = new AbortController();
  let requests = 0;
  const originalNow = Date.now;
  const expires = originalNow() + 60_000;
  try {
    globalThis.fetch = async () => {
      requests++; Date.now = () => expires;
      return Response.json({ requestToken: 'proof' }, { headers: { 'Cache-Control': 'no-store', 'X-Content-Type-Options': 'nosniff' } });
    };
    assert.match(await createRole('Reports', expires, owner.signal, () => assert.fail()), /expired/);
    assert.equal(requests, 1);
  } finally { Date.now = originalNow; globalThis.fetch = original; delete globalThis.window; }
});
