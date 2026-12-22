import test from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { renderToStaticMarkup } from 'react-dom/server';
import { createElement } from 'react';
import { validate, validatePublicKey, validateDevice, validateBrowser, browserOrigin, validateNative, validateClone, validateEdit, validateReplacement, text, callback, utc, addressable, validateMachine } from './input.mjs';
import { retired } from './retirement.mjs';
import { observe, created, cloned, edited, replaced, keyReplaced, lifecycleChanged, reason } from './observation.mjs';
import { EditorController } from './controller.mjs';
import { editorClient } from './client.mjs';
import { bindLifecycle } from './lifecycle.mjs';
import { focusList } from "./focus.mjs";
import { CloneForm, CreateForm, CreateFields, UpdateForm, LifecycleForm, DetailsView, ProblemView } from './views.mjs';
const now=Date.parse('2026-11-01T12:00:00Z');
const draft={clientId:'example-web',displayName:'Example',redirectUris:'https://client.example/callback',credentialExpiresAt:'2030-01-01T00:00:00Z'};
const input=validate(draft,now).input;
const details={retired:false,retirement:null,id:'opaque-id',clientId:input.clientId,displayName:input.displayName,redirectUris:input.redirectUris,profile:'managed-web-v1',editable:true,enabled:true,credential:{issuedAt:'2026-11-01T12:00:00Z',expiresAt:input.credentialExpiresAt},expiresAt:'2026-11-01T12:01:00Z'};
const tag=id=>`"${createHash('sha256').update(id).digest('hex')}-1"`;
const secret=Buffer.alloc(32,91).toString('base64');
const read={status:200,value:details,etag:tag(details.id)};
const success={status:201,value:{application:details,clientSecret:secret},etag:read.etag};
const session={kind:'authenticated',subject:'synthetic-subject',expires:now+120000};
const proof={status:200,value:{requestToken:'native_request-proof'}};
const deferred=()=>{let resolve,reject;const promise=new Promise((a,b)=>{resolve=a;reject=b});return {promise,resolve,reject}};
function setup(t, overrides={}, clock=()=>now) {
 const states=[],calls={token:0,create:0,details:0};const client={
 token:async()=>{calls.token++;return proof},create:async()=>{calls.create++;return success},details:async()=>{calls.details++;return read},...overrides};
 const owner=new EditorController(client,state=>states.push(state),clock);owner.authorize(session);t.after(()=>owner.dispose());
 return {owner,states,calls};
}
const headers={'content-type':'application/json','cache-control':'no-store','x-content-type-options':'nosniff','etag':read.etag};

test('Given_explicit_creation_fields_When_validated_Then_exact_values_and_UTC_are_preserved',()=>{
 assert.deepEqual(validate(draft,now),{input,errors:{}});
 for (const postLogoutRedirectUri of [draft.redirectUris, 'https://client.example/out?', 'https://client.example/out#', 'http://client.example/out'])
   assert.ok(validate({...draft,postLogoutRedirectUri},now).errors.postLogoutRedirectUri);
 assert.equal(validate({...draft,displayName:' Name 😀 ',redirectUris:draft.redirectUris+'\nhttps://client.example/other'},now).input.displayName,' Name 😀 ');
 for(const [field,values] of Object.entries({clientId:['',' ','a b','a\u0085b','x'.repeat(101),'x\u0000','\ud800'],displayName:['','x'.repeat(201),'\udc00'],redirectUris:['','http://client.example/a','https://u:p@client.example/a','https://client.example/a#f',' https://client.example/a','https://CLIENT.example/a','https://client.example','https://client.example/%zz','https://client.example/a\nhttps://client.example/a',Array(11).fill(draft.redirectUris).join('\n')],credentialExpiresAt:['','2026-11-01T12:00:00Z','2030-02-30T00:00:00Z','2030-01-01T00:00:00+00:00','2030-01-01T00:00:00.000Z']}))for(const value of values)assert.ok(validate({...draft,[field]:value},now).errors[field]);
 assert.ok(validate({...draft,redirectUris:'x'.repeat(32769)},now).errors.redirectUris);
 for(const value of [null,3,'','\ud800x','x\udc00','\ud800'])assert.equal(text(value,400),false);
 assert.equal(text('😀',2),true);assert.equal(callback('not a URL'),false);assert.equal(callback('https://'),false);
 for(const value of [null,'0000-01-01T00:00:00Z','2030-13-01T00:00:00Z'])assert.equal(Number.isNaN(utc(value)),true);
 for(const id of ['.','..','ANTIFORGERY','antiforgery',''])assert.equal(addressable(id),false);
 assert.equal(addressable('opaque /?% identifier'),true);
});

test('Given_managed_and_readonly_details_When_observed_Then_only_exact_sanitized_projections_survive',async()=>{
 const value=await observe(read,details.id,now);assert.deepEqual(value,{details,expires:now+60000,etag:read.etag});assert.notEqual(value.details,details);
 const readonly={...details,editable:false,enabled:null,profile:null,credential:null,redirectUris:[],displayName:null};
 assert.deepEqual((await observe({status:200,value:readonly},details.id,now)).details,readonly);
 assert.ok(await observe({...read,etag:read.etag.replace('-1"','-2"')},details.id,now));
 assert.ok(await observe({...read,value:{...details,credential:{...details.credential,expiresAt:'2026-01-01T00:00:00Z',issuedAt:'2025-01-01T00:00:00Z'}}},details.id,now));
 for(const [status,expected] of [[400,'invalid'],[401,'expired'],[403,'forbidden'],[404,'missing'],[409,'conflict'],[503,'unavailable']])assert.equal(reason(status),expected);
});

test('Given_untrusted_details_When_shape_binding_or_deadline_is_invalid_Then_no_metadata_is_retained',async()=>{
 const variants=[null,[],{}, {...details,extra:secret}, {...details,id:''}, {...details,id:'other'}, {...details,clientId:''},{...details,displayName:3},{...details,displayName:'x'.repeat(201)},{...details,editable:'true'},{...details,redirectUris:null},{...details,profile:'other'},{...details,redirectUris:[]},{...details,redirectUris:Array(11).fill(draft.redirectUris)},{...details,redirectUris:[draft.redirectUris,draft.redirectUris]},{...details,redirectUris:['http://bad.example/']},{...details,credential:null},{...details,credential:{...details.credential,extra:true}},{...details,credential:{...details.credential,issuedAt:input.credentialExpiresAt}},{...details,expiresAt:'invalid'},{...details,expiresAt:'2026-11-01T12:00:00Z'},{...details,expiresAt:'2026-11-01T12:06:00Z'}];
 for(const value of variants)assert.equal(await observe({...read,value},details.id,now),null);
 for(const etag of [undefined,'','W/'+read.etag,'"'+'A'.repeat(64)+'-1"',tag('foreign'),'"'+'a'.repeat(64)+'-9223372036854775808"'])assert.equal(await observe({...read,etag},details.id,now),null);
 const readonly={...details,editable:false,enabled:null,profile:null,credential:null,redirectUris:[]};
 for(const value of [{...readonly,profile:'managed-web-v1'},{...readonly,credential:details.credential},{...readonly,redirectUris:details.redirectUris}])assert.equal(await observe({status:200,value},details.id,now),null);
 assert.equal(await observe({status:200,value:readonly,etag:read.etag},details.id,now),null);
});

test('Given_created_output_When_checked_Then_secret_and_requested_configuration_are_bound',async()=>{
 assert.equal((await created(success,input,now)).secret,secret);
 for(const value of [null,{}, {...success.value,extra:true},{...success.value,clientSecret:'short'},{...success.value,clientSecret:secret.slice(0,-2)+'B='}])assert.equal(await created({...success,value},input,now),null);
 assert.equal(await created({...success,status:200},input,now),null);
 for(const application of [{...details,clientId:'other'},{...details,displayName:'other'},{...details,redirectUris:['https://other.example/callback']},{...details,credential:{...details.credential,expiresAt:'2031-01-01T00:00:00Z'}},{...details,editable:false,enabled:null,profile:null,credential:null,redirectUris:[]}])assert.equal(await created({...success,value:{...success.value,application}},input,now),null);
 assert.equal(await created({...success,etag:read.etag.replace('-1"','-2"')},input,now),null);
 const expiredInput={...input,credentialExpiresAt:'2026-11-01T11:59:59Z'};
 assert.equal(await created({...success,value:{...success.value,application:{...details,credential:{issuedAt:'2026-11-01T11:00:00Z',expiresAt:expiredInput.credentialExpiresAt}}}},expiredInput,now),null);
});

test('Given_new_form_When_submitted_twice_Then_only_one_native_token_and_mutation_are_sent',async t=>{
 const pending=deferred();let posts=0;const {owner,states,calls}=setup(t,{token:()=>{calls.token++;return pending.promise},create:async(body,csrf)=>{posts++;assert.deepEqual(body,input);assert.equal(csrf,proof.value.requestToken);return success}});
 owner.newForm();const first=owner.create(draft);assert.equal(states.at(-1).kind,'working');await owner.create(draft);pending.resolve(proof);await first;
 assert.equal(calls.token,1);assert.equal(posts,1);assert.equal(states.at(-1).secret,secret);assert.equal(states.at(-1).expires,now+60000);
 owner.dismiss();assert.equal(states.at(-1).kind,'details');assert.equal(JSON.stringify(states.at(-1)).includes(secret),false); assert.equal(states.at(-1).registered, undefined);owner.dismiss();owner.list();assert.deepEqual(states.at(-1),{kind:'list'});
 {
 const sent=[];
 const {owner,states}=setup(t,{create:async(body,csrf)=>{sent.push({body,csrf});return {...success,value:{...success.value,application:{...details,requirePar:true}}}}});
 owner.newForm();
 await owner.create(draft,'par-web');
 assert.deepEqual(sent,[{body:{...input,requirePar:true},csrf:proof.value.requestToken}]);
 assert.equal(states.at(-1).secret,secret);
 assert.equal(states.at(-1).details.requirePar,true);
 assert.equal(await created(success,{...input,requirePar:true},now),null);
 }
 {
 const postLogoutRedirectUri='https://client.example/logout';
 const registered={...input,postLogoutRedirectUri};
 const {owner,states}=setup(t,{create:async body=>{assert.deepEqual(body,registered);return {...success,value:{...success.value,application:{...details,postLogoutRedirectUri}}}}});
 owner.newForm();
 await owner.create({...draft,postLogoutRedirectUri},'web');
 assert.equal(states.at(-1).details.postLogoutRedirectUri,postLogoutRedirectUri);
 assert.equal(await created(success,registered,now),null);
 owner.dismiss();owner.open('edit');
 assert.ok((await owner.edit({displayName:draft.displayName,redirectUris:postLogoutRedirectUri})).redirectUris);
 }
});

test('Given_invalid_form_or_authority_When_submitted_Then_no_network_mutation_occurs',async t=>{
 const {owner,states,calls}=setup(t);await owner.create(draft);assert.equal(calls.token,0);
 owner.newForm();assert.ok((await owner.create({...draft,clientId:''})).clientId);assert.equal(calls.token,0);
 owner.authorize({kind:'anonymous'});owner.newForm();assert.deepEqual(states.at(-1),{kind:'problem',reason:'expired',outcome:'not-sent'});
 await owner.details(details.id);assert.equal(calls.details,0);owner.authorize(session);owner.newForm();owner.authorize({...session,subject:'different'});assert.equal(states.at(-1).reason,'expired');
 owner.dispose();const length=states.length;owner.authorize(session);owner.newForm();owner.list();await owner.details(details.id);await owner.create(draft);owner.suspend();owner.checkDeadline();assert.equal(states.length,length);
});

test('Given_preflight_failure_When_creation_is_prepared_Then_no_POST_is_sent',async t=>{
 for(const value of [{status:401},{status:403},{status:503},{status:200,value:null},{status:200,value:{requestToken:''}},{status:200,value:{requestToken:'x'.repeat(4097)}},{status:200,value:{requestToken:'bad\n'}},{status:200,value:{requestToken:3}}]){
  const {owner,states,calls}=setup(t,{token:async()=>value});owner.newForm();await owner.create(draft);assert.equal(calls.create,0);assert.equal(states.at(-1).outcome,'not-sent');owner.dispose();
 }
 const {owner,states}=setup(t,{token:async()=>{throw new Error(secret)}});owner.newForm();await owner.create(draft);assert.deepEqual(states.at(-1),{kind:'problem',reason:'unavailable',outcome:'not-sent'});
});

test('Given_dispatched_creation_When_any_response_is_unconfirmed_Then_outcome_is_ambiguous_without_retry',async t=>{
 for(const value of [{status:400},{status:401},{status:403},{status:409},{status:503},{...success,value:{}},{...success,etag:tag('foreign')}]){
  let posts=0;const {owner,states}=setup(t,{create:async()=>{posts++;return value}});owner.newForm();await owner.create(draft);assert.equal(states.at(-1).outcome,'unknown');await owner.create(draft);assert.equal(posts,1);assert.equal(JSON.stringify(states.at(-1)).includes(secret),false);owner.dispose();
 }
 const {owner,states}=setup(t,{create:async()=>{throw new Error(secret)}});owner.newForm();await owner.create(draft);assert.deepEqual(states.at(-1),{kind:'problem',reason:'unavailable',outcome:'unknown'});
});

test('Given_original_deadline_When_token_or_response_arrives_late_Then_no_secret_or_renewal_is_published',async t=>{
 for(const phase of ['token','create']){
  let clock=now;const delayed=deferred();const overrides={[phase]:()=>delayed.promise};const {owner,states,calls}=setup(t,overrides,()=>clock);
  owner.newForm();const work=owner.create(draft);await Promise.resolve();clock=session.expires;delayed.resolve(phase==='token'?proof:success);await work;
  assert.equal(states.at(-1).reason,'expired');assert.equal(states.at(-1).outcome,phase==='token'?'not-sent':'unknown');assert.equal(JSON.stringify(states.at(-1)).includes(secret),false);if(phase==='token')assert.equal(calls.create,0);owner.dispose();
 }
 let clock=now;const {owner,states}=setup(t,{},()=>clock);owner.newForm();clock=session.expires;await owner.create(draft);assert.equal(states.at(-1).reason,'expired');
});

test('Given_pending_mutation_When_view_or_authority_changes_Then_late_success_cannot_restore_secrets',async t=>{
 for(const action of ['suspend','dispose','list','newForm','details','authority'])for(const failure of [false,true]){
  const delayed=deferred();const {owner,states}=setup(t,{create:()=>delayed.promise});owner.newForm();const work=owner.create(draft);await Promise.resolve();
  if(action==='authority')owner.authorize({kind:'anonymous'});else if(action==='details')await owner.details(details.id);else owner[action]();
  const length=states.length;if(failure)delayed.reject(new Error(secret));else delayed.resolve(success);await work;assert.equal(states.length,length);assert.equal(JSON.stringify(states.at(-1)).includes(secret),false);owner.dispose();
 }
});

test('Given_verified_details_When_read_or_superseded_Then_only_current_sanitized_data_is_visible',async t=>{
 const {owner,states}=setup(t);await owner.details(details.id);assert.equal(states.at(-1).kind,'details'); assert.equal(states.at(-1).registered, undefined);assert.equal(JSON.stringify(states.at(-1)).includes(secret),false);
 for(const value of [{status:401},{status:403},{status:404},{status:503},{status:200,value:{}}]){const item=setup(t,{details:async()=>value});await item.owner.details(details.id);assert.equal(item.states.at(-1).kind,'problem');item.owner.dispose();}
 for(const fail of [false,true]){const delayed=deferred();const item=setup(t,{details:()=>delayed.promise});const work=item.owner.details(details.id);item.owner.list();const length=item.states.length;if(fail)delayed.reject(new Error(secret));else delayed.resolve(read);await work;assert.equal(item.states.length,length);item.owner.dispose();}
 const failed=setup(t,{details:async()=>{throw new Error(secret)}});await failed.owner.details(details.id);assert.equal(failed.states.at(-1).reason,'unavailable');
});

test('Given_observation_crypto_wait_When_view_changes_Then_verified_but_stale_output_is_discarded',async t=>{
 const original=crypto.subtle.digest;let pending,entered=false;
 crypto.subtle.digest=function(...args){entered=true;return pending.promise.then(()=>original.apply(this,args))};
 try{for(const create of [false,true]){pending=deferred();entered=false;const {owner,states}=setup(t);if(create)owner.newForm();const work=create?owner.create(draft):owner.details(details.id);while(!entered)await Promise.resolve();owner.suspend();const length=states.length;pending.resolve();await work;assert.equal(states.length,length);owner.dispose();}}
 finally{crypto.subtle.digest=original;}
});

test('Given_secret_display_When_original_deadline_or_hiding_occurs_Then_current_state_drops_all_sensitive_values',async t=>{
 let clock=now;const {owner,states}=setup(t,{},()=>clock);owner.checkDeadline();owner.newForm();await owner.create(draft);owner.authorize(session);owner.checkDeadline();assert.equal(states.at(-1).kind,'created');clock=now+60000;owner.dismiss();assert.equal(states.at(-1).reason,'display-expired');assert.equal(states.at(-1).outcome,'created');assert.equal(JSON.stringify(states.at(-1)).includes(secret),false);
 clock=now;owner.newForm();await owner.create(draft);owner.suspend();assert.deepEqual(states.at(-1),{kind:'problem',reason:'cleared',outcome:'created'});owner.suspend();assert.equal(states.at(-1).outcome,'created');
});

test('Given_display_timer_When_it_fires_Then_original_deadline_clears_without_polling',async t=>{
 t.mock.timers.enable({apis:['setTimeout','Date'],now});const {owner,states,calls}=setup(t,{},()=>Date.now());owner.newForm();await owner.create(draft);t.mock.timers.tick(60000);assert.equal(states.at(-1).reason,'display-expired');assert.equal(calls.create,1);assert.equal(calls.token,1);
});

test('Given_document_lifecycle_When_hidden_or_pagehide_fires_Then_synchronous_owner_erasure_precedes_return',async t=>{
 const page=new EventTarget(),document=new EventTarget();document.visibilityState='visible';const {owner,states}=setup(t);owner.newForm();await owner.create(draft);let synchronized=0;
 const remove=bindLifecycle(owner,page,document,action=>{synchronized++;action()});document.visibilityState='hidden';document.dispatchEvent(new Event('visibilitychange'));assert.equal(synchronized,1);assert.equal(JSON.stringify(states.at(-1)).includes(secret),false);
 document.visibilityState='visible';document.dispatchEvent(new Event('visibilitychange'));page.dispatchEvent(new Event('pageshow'));page.dispatchEvent(new Event('pagehide'));assert.equal(synchronized,2);
 remove();page.dispatchEvent(new Event('pagehide'));document.visibilityState='hidden';document.dispatchEvent(new Event('visibilitychange'));assert.equal(synchronized,2);
});

test('Given_generated_transport_When_operations_run_Then_paths_proofs_and_credentials_are_fixed',async()=>{
 const original=globalThis.fetch;globalThis.window={location:{origin:'https://bff.example.test'}};const requests=[];
 globalThis.fetch=async request=>{requests.push(request);return new Response(JSON.stringify(request.method==='POST'?success.value:request.url.endsWith('antiforgery')?proof.value:details),{status:request.method==='POST'?201:200,headers})};
 try{const client=editorClient(),signal=new AbortController().signal;assert.deepEqual(await client.token(signal),proof);assert.equal((await client.details("opaque /!?'id",signal)).status,200);assert.deepEqual(await client.create(input,proof.value.requestToken,signal),success);
  assert.equal(requests[0].url,'https://bff.example.test/bff/api/v1/applications/antiforgery');assert.equal(new URL(requests[1].url).pathname,'/bff/api/v1/applications/opaque%20%2F%21%3F%27id');assert.equal(requests[2].url,'https://bff.example.test/bff/api/v1/applications');assert.equal(requests[2].method,'POST');assert.equal(requests[2].headers.get('content-type'),'application/json');assert.equal(requests[2].headers.get('X-CSRF-TOKEN'),proof.value.requestToken);assert.deepEqual(await requests[2].json(),input);
  const native = validateNative(draft).input;
  await client.createNative(native, proof.value.requestToken, signal);
  assert.equal(requests[3].url, 'https://bff.example.test/bff/api/v1/applications/native-registrations');
  assert.equal(requests[3].headers.get('X-CSRF-TOKEN'), proof.value.requestToken);
  assert.deepEqual(await requests[3].json(), native);
  const browser = validateBrowser({ ...draft, origins: 'https://portal.example' }).input;
  await client.createBrowser(browser, proof.value.requestToken, signal);
  assert.equal(requests[4].url, 'https://bff.example.test/bff/api/v1/applications/browser-registrations');
  assert.deepEqual(await requests[4].json(), browser);
  const device = validateDevice(draft).input;
  await client.createDevice(device, proof.value.requestToken, signal);
  assert.equal(requests[5].url, 'https://bff.example.test/bff/api/v1/applications/device-registrations');
  assert.deepEqual(await requests[5].json(), { clientId: draft.clientId, displayName: draft.displayName });
  const machine = validateMachine(draft, now).input;
  await client.createMachine(machine, proof.value.requestToken, signal);
  assert.equal(requests[6].url, 'https://bff.example.test/bff/api/v1/applications/machine-registrations');
  assert.equal(requests[6].headers.get('X-CSRF-TOKEN'), proof.value.requestToken);
  assert.deepEqual(await requests[6].json(), machine);
  const publicKey={kty:'RSA',kid:'orders',alg:'RS256',use:'sig',n:Buffer.alloc(384,191).toString('base64url'),e:'AQAB'};
  const registerKey={application:machine,publicKey};
  await client.createMachineKey(registerKey,proof.value.requestToken,signal);
  assert.equal(requests[7].url,'https://bff.example.test/bff/api/v1/applications/machine-key-registrations');
  assert.deepEqual(await requests[7].json(),registerKey);
  const rotation={publicKey,credentialExpiresAt:machine.credentialExpiresAt,confirm:true};
  await client.replaceKey('opaque /?id',read.etag,rotation,proof.value.requestToken,signal);
  assert.ok(requests[8].url.endsWith('/opaque%20%2F%3Fid/key-replacements'));assert.equal(requests[8].headers.get('If-Match'),read.etag);
  assert.equal(requests[8].headers.get('X-CSRF-TOKEN'),proof.value.requestToken);assert.deepEqual(await requests[8].json(),rotation);

  await client.createWebKey({application:input,publicKey},proof.value.requestToken,signal);
  assert.equal(requests[9].url,'https://bff.example.test/bff/api/v1/applications/web-key-registrations');
  assert.equal(requests[9].headers.get('X-CSRF-TOKEN'),proof.value.requestToken);
  assert.deepEqual(await requests[9].json(),{application:input,publicKey});
  for(const request of requests){assert.equal(request.credentials,'same-origin');assert.equal(request.cache,'no-store');assert.equal(request.redirect,'error');assert.equal(request.headers.has('authorization'),false)}
  await assert.rejects(()=>client.details('AnTiFoRgErY',signal));assert.equal(requests.length,10);
 }finally{globalThis.fetch=original;delete globalThis.window;}
});

test('Given_hostile_transport_When_media_headers_redirect_or_size_changes_Then_no_unbounded_or_private_body_survives',async()=>{
 const original=globalThis.fetch;globalThis.window={location:{origin:'https://bff.example.test'}};
 try{const client=editorClient(),signal=new AbortController().signal;
  for(const status of [400,401,403,409,503]){globalThis.fetch=async()=>new Response(secret,{status});assert.deepEqual(await client.token(signal),{status,value:undefined});}
  const invalid=[new Response('{}'),new Response('{}',{headers:{...headers,'cache-control':'public'}}),new Response('{}',{headers:{...headers,'x-content-type-options':'other'}}),new Response(null,{headers}),new Response('x'.repeat(524289),{headers}),new Response('{',{headers})];
  const redirected=new Response('{}',{headers});Object.defineProperty(redirected,'redirected',{value:true});invalid.push(redirected);
  for(const response of invalid){globalThis.fetch=async()=>response;await assert.rejects(()=>client.token(signal));}
  globalThis.fetch=async()=>new Response(new ReadableStream({start(controller){controller.error(new Error(secret))}}),{headers});await assert.rejects(()=>client.token(signal));
 }finally{globalThis.fetch=original;delete globalThis.window;}
});

test('Given_rendered_forms_and_details_When_reviewed_Then_labels_safe_text_and_one_time_output_are_explicit',()=>{
 const form=renderToStaticMarkup(createElement(CreateForm,{submit:async()=>({}),cancel:()=>{}}));
 for(const name of ['clientId','displayName','redirectUris','credentialExpiresAt']){assert.ok(form.includes(`for="editor-${name}"`));assert.ok(form.includes(`id="editor-${name}-help"`));}
 assert.ok(form.includes('YYYY-MM-DDTHH:mm:ssZ'));assert.ok(form.includes('explicitly replace a lost secret'));assert.equal(form.includes('value="2030'),false);
 const visible=renderToStaticMarkup(createElement(DetailsView,{details:{...details,displayName:'<img src=x onerror=evil()>'},secret,dismiss:()=>{}}));assert.ok(visible.includes(secret));assert.ok(visible.includes('&lt;img'));assert.equal(visible.includes('<img'),false);assert.equal(visible.includes('aria-live'),false);assert.match(visible, /readonly=""/i);
 assert.match(visible, /id="secret-warning">[^<]*only time/);
 assert.match(visible, /<textarea[^>]*aria-describedby="secret-warning secret-help"/);
 assert.match(visible, /<button[^>]*type="button"[^>]*aria-describedby="secret-help"[^>]*>I’ve saved it — hide secret/);
 assert.equal(visible.split(secret).length, 2);
 const hidden=renderToStaticMarkup(createElement(DetailsView,{details,dismiss:()=>{}}));assert.equal(hidden.includes(secret),false);assert.ok(hidden.includes('Details never return'));
 assert.doesNotMatch(hidden, /secret-help|secret-warning|created-client-secret/);
 const readonly=renderToStaticMarkup(createElement(DetailsView,{details:{...details,editable:false,credential:null,redirectUris:[],displayName:null},dismiss:()=>{}}));assert.ok(readonly.includes('Read-only registration'));assert.ok(readonly.includes('Unnamed application'));
 for(const reason of ['expired','forbidden','missing','conflict','invalid','cleared','unavailable','display-expired'])for(const outcome of ['unknown','created','not-sent']){const html=renderToStaticMarkup(createElement(ProblemView,{state:{kind:'problem',reason,outcome}}));assert.equal(html.includes(secret),false);if(outcome==='unknown')assert.ok(html.includes('may have been created'));assert.equal(html.includes('Retry'),false);}
});


test('Given_ordered_server_callbacks_When_creation_used_reverse_order_Then_exact_set_is_accepted',async()=>{
 const callbacks=['https://z.example/callback','https://a.example/callback'];
 const requested={...input,redirectUris:callbacks};
 const result={...success,value:{...success.value,application:{...details,redirectUris:[...callbacks].sort()}}};
 assert.equal((await created(result,requested,now)).secret,secret);
 assert.deepEqual(requested.redirectUris,callbacks);
 for(const redirects of [[callbacks[0]],[...callbacks,'https://extra.example/callback'],[callbacks[0],'https://other.example/callback']])assert.equal(await created({...result,value:{...result.value,application:{...details,redirectUris:redirects}}},requested,now),null);
});

test('Given_independent_authority_and_credential_deadlines_When_secret_is_displayed_Then_earliest_original_deadline_wins',async t=>{
 for(const boundary of ['session','credential']){
  let clock=now;
  const expiry='2026-11-01T12:00:20Z';
  const result=boundary==='credential'?{...success,value:{...success.value,application:{...details,credential:{...details.credential,expiresAt:expiry}}}}:success;
  const {owner,states}=setup(t,{create:async()=>result},()=>clock);
  if(boundary==='session')owner.authorize({...session,expires:now+20000});
  owner.newForm();await owner.create(boundary==='credential'?{...draft,credentialExpiresAt:expiry}:draft);
  assert.equal(states.at(-1).kind,'created');assert.equal(states.at(-1).expires,now+20000);
  clock=now+20000;owner.checkDeadline();assert.equal(states.at(-1).reason,boundary==='session'?'expired':'display-expired');assert.equal(JSON.stringify(states.at(-1)).includes(secret),false);owner.dispose();
 }
});

test('Given_pending_native_proof_When_owner_changes_Then_late_proof_cannot_dispatch_a_mutation',async t=>{
 for(const action of ['suspend','newForm','authority','dispose']){
  const pending=deferred();const {owner,states,calls}=setup(t,{token:()=>pending.promise});owner.newForm();const work=owner.create(draft);
  if(action==='authority')owner.authorize({...session,subject:'other'});else owner[action]();
  const length=states.length;pending.resolve(proof);await work;assert.equal(calls.create,0);assert.equal(states.length,length);owner.dispose();
 }
});

test('Given_crypto_verification_in_flight_When_original_deadline_passes_Then_no_response_is_published',async t=>{
 const original=crypto.subtle.digest;
 try{for(const create of [false,true]){
  const pending=deferred();let entered=false,clock=now;
  crypto.subtle.digest=function(...args){entered=true;return pending.promise.then(()=>original.apply(this,args))};
  const {owner,states}=setup(t,{},()=>clock);if(create)owner.newForm();
  const work=create?owner.create(draft):owner.details(details.id);while(!entered)await Promise.resolve();
  clock=session.expires;pending.resolve();await work;assert.equal(states.at(-1).reason,'expired');assert.equal(states.at(-1).outcome,create?'unknown':'not-sent');assert.equal(JSON.stringify(states.at(-1)).includes(secret),false);owner.dispose();
 }}finally{crypto.subtle.digest=original;}
});


test('Given_failed_local_validation_When_fields_render_Then_each_error_has_label_description_and_summary_link',()=>{
 const invalid={...draft,clientId:'',displayName:'',redirectUris:'http://bad.example/',credentialExpiresAt:''};
 const errors=validate(invalid,now).errors;
 const html=renderToStaticMarkup(createElement(CreateFields,{draft:invalid,errors,setDraft:()=>{},summary:{current:null}}));
 assert.equal(Object.keys(errors).length,4);assert.ok(html.includes('role="alert"'));assert.ok(html.includes('tabindex="-1"'));
 for(const name of Object.keys(errors)){
  assert.ok(html.includes(`href="#editor-${name}"`));assert.ok(html.includes(`for="editor-${name}"`));assert.ok(html.includes(`id="editor-${name}-error"`));
  assert.ok(html.includes(`aria-describedby="editor-${name}-help editor-${name}-error"`));
 }
 assert.equal((html.match(/aria-invalid="true"/g)||[]).length,4);
});

test('Given_expired_session_When_returning_to_list_Then_focus_uses_enabled_button_or_stable_heading',()=>{
 const calls=[],heading={focus:()=>calls.push('heading')};
 focusList({disabled:false,focus:()=>calls.push('button')},heading);
 focusList({disabled:true,focus:()=>assert.fail('disabled target')},heading);
 focusList(null,heading);focusList(null,null);assert.deepEqual(calls,['button','heading','heading']);
 const html=renderToStaticMarkup(createElement(ProblemView,{state:{kind:'problem',reason:'display-expired',outcome:'created'}}));
 assert.ok(html.includes('Return to applications'));assert.equal(html.includes('href="/bff/login"'),false);assert.equal(html.includes('Your session observation has ended'),false);
});

test('Given_credential_expiring_during_preflight_When_native_proof_arrives_Then_no_POST_is_sent',async t=>{
 let clock=now;const pending=deferred();const {owner,states,calls}=setup(t,{token:()=>pending.promise},()=>clock);
 owner.newForm();const work=owner.create({...draft,credentialExpiresAt:'2026-11-01T12:00:20Z'});clock=now+20000;pending.resolve(proof);await work;
 assert.equal(calls.create,0);assert.deepEqual(states.at(-1),{kind:'problem',reason:'invalid',outcome:'not-sent'});
});

test('Given_managed_metadata_When_names_or_whole_second_instants_are_invalid_Then_response_is_rejected',async()=>{
 for(const value of [{...details,clientId:'with space'},{...details,displayName:null},{...details,displayName:''},{...details,displayName:'control\u0000'},{...details,credential:{...details.credential,issuedAt:'2026-11-01T12:00:00.1Z'}},{...details,credential:{...details.credential,expiresAt:'2030-01-01T00:00:00.1Z'}}])assert.equal(await observe({...read,value},details.id,now),null);
 assert.ok(await observe({...read,value:{...details,credential:{issuedAt:'2026-11-01T12:00:00+00:00',expiresAt:'2030-01-01T00:00:00+00:00'}}},details.id,now));
});

const editDraft={displayName:'Changed name',redirectUris:'https://changed.example/callback'};
const editInput=validateEdit(editDraft).input;
const replacementDraft={confirmed:true,credentialExpiresAt:'2031-01-01T00:00:00Z'};
const editResult={status:200,etag:read.etag.replace('-1"','-2"'),value:{...details,...editInput,expiresAt:'2026-11-01T12:02:00Z'}};
const replacementResult={status:200,etag:editResult.etag,value:{application:{...details,credential:{issuedAt:details.credential.issuedAt,expiresAt:replacementDraft.credentialExpiresAt}},clientSecret:secret}};
async function updateSetup(t,action,overrides={},clock=()=>now){
 const sent=[];const item=setup(t,{edit:async(...args)=>{sent.push(args);return editResult},replace:async(...args)=>{sent.push(args);return replacementResult},...overrides},clock);
 await item.owner.details(details.id);item.owner.open(action);return {...item,sent};
}

test('Given_edit_and_replacement_input_When_validated_Then_identity_is_immutable_and_confirmation_expiry_are_explicit',()=>{
 const collision = validateEdit(editDraft, details.profile, editDraft.redirectUris);
 assert.equal(collision.input, undefined);
 assert.match(collision.errors.redirectUris, /separate from the sign-out return URL/);
 assert.deepEqual(validateEdit(editDraft, details.profile, 'https://other.example/logout').input, editInput);
 assert.deepEqual(validateEdit({...editDraft,clientId:'injected',credentialExpiresAt:draft.credentialExpiresAt}).input,editInput);
 for(const invalid of [{displayName:''},{displayName:'x'.repeat(201)},{redirectUris:''},{redirectUris:'http://bad.example/'},{redirectUris:Array(11).fill(draft.redirectUris).join('\n')},{redirectUris:draft.redirectUris+'\n'+draft.redirectUris},{redirectUris:'x'.repeat(32769)}])assert.ok(Object.keys(validateEdit({...editDraft,...invalid}).errors).length);
 assert.equal(validateEdit({...editDraft,redirectUris:'https://z.example/\nhttps://a.example/'}).input.redirectUris.length,2);
 assert.deepEqual(validateReplacement({...replacementDraft,clientSecret:'injected'},now),{errors:{},input:replacementDraft});
 for(const confirmed of [false,undefined,'true',1])assert.ok(validateReplacement({...replacementDraft,confirmed},now).errors.confirmed);
 for(const credentialExpiresAt of ['',details.credential.issuedAt,'2031-02-30T00:00:00Z','2031-01-01T00:00:00+00:00'])assert.ok(validateReplacement({...replacementDraft,credentialExpiresAt},now).errors.credentialExpiresAt);
});

test('Given_update_response_When_revision_identity_or_action_fields_drift_Then_no_successor_is_accepted',async()=>{
 const base=await observe(read,details.id,now);
 assert.ok(await edited(editResult,base,editInput,now));assert.equal((await replaced(replacementResult,base,replacementDraft,now)).secret,secret);
 for(const changed of [{status:201},{etag:read.etag},{etag:read.etag.replace('-1"','-3"')},{etag:tag('other')},{value:null},{value:{...editResult.value,id:'other'}},{value:{...editResult.value,clientId:'other'}},{value:{...editResult.value,profile:'other'}},{value:{...editResult.value,editable:false,enabled:null,profile:null,credential:null,redirectUris:[]}},{value:{...editResult.value,displayName:'other'}},{value:{...editResult.value,redirectUris:details.redirectUris}},{value:{...editResult.value,credential:{...details.credential,issuedAt:'2026-10-01T00:00:00Z'}}},{value:{...editResult.value,credential:{...details.credential,expiresAt:'2032-01-01T00:00:00Z'}}}])assert.equal(await edited({...editResult,...changed},base,editInput,now),null);
 for(const changed of [{expires:now},{etag:null},{etag:'invalid'},{details:{...details,editable:false}}])assert.equal(await edited(editResult,{...base,...changed},editInput,now),null);
 const old={issuedAt:'2025-01-01T00:00:00Z',expiresAt:'2026-01-01T00:00:00Z'};
 assert.ok(await edited({...editResult,value:{...editResult.value,credential:old}},{...base,details:{...details,credential:old}},editInput,now));
 for(const value of [null,{}, {...replacementResult.value,extra:true},{...replacementResult.value,clientSecret:3},{...replacementResult.value,clientSecret:'short'},{...replacementResult.value,clientSecret:secret.slice(0,-2)+'B='}])assert.equal(await replaced({...replacementResult,value},base,replacementDraft,now),null);
 assert.equal(await replaced(replacementResult,base,{...replacementDraft,confirmed:false},now),null);
 for(const changed of [{displayName:'other'},{redirectUris:editInput.redirectUris},{credential:{...replacementResult.value.application.credential,expiresAt:draft.credentialExpiresAt}},{credential:{...replacementResult.value.application.credential,issuedAt:'2026-10-01T00:00:00Z'}}])assert.equal(await replaced({...replacementResult,value:{...replacementResult.value,application:{...replacementResult.value.application,...changed}}},base,replacementDraft,now),null);
 const expired={...replacementDraft,credentialExpiresAt:'2026-11-01T11:59:59Z'};
 assert.equal(await replaced({...replacementResult,value:{...replacementResult.value,application:{...details,credential:{issuedAt:'2025-01-01T00:00:00Z',expiresAt:expired.credentialExpiresAt}}}},{...base,details:{...details,credential:{...details.credential,issuedAt:'2025-01-01T00:00:00Z'}}},expired,now),null);
 assert.ok(await replaced({...replacementResult,value:{...replacementResult.value,application:{...replacementResult.value.application,credential:{...replacementResult.value.application.credential,issuedAt:'2026-11-01T12:00:01Z'}}}},base,replacementDraft,now));
 const huge=read.etag.replace('-1"','-9007199254740993"');
 assert.ok(await edited({...editResult,etag:huge.replace('993"','994"')},{...base,etag:huge},editInput,now));
});

test('Given_explicit_update_forms_When_saved_or_cancelled_Then_secret_is_cleared_and_original_observation_is_not_renewed',async t=>{
 for(const action of ['edit','replace']){
  const item=await updateSetup(t,action);const {owner,states,sent}=item;
  assert.equal(states.at(-1).kind,action==='edit'?'edit-form':'replacement-form');
  owner.cancelForm();assert.equal(states.at(-1).kind,'details');owner.cancelForm();owner.open(action);
  assert.ok(Object.keys(await owner[action](action==='edit'?{...editDraft,displayName:''}:{...replacementDraft,confirmed:false})).length);assert.equal(sent.length,0);
  await owner[action](action==='edit'?editDraft:replacementDraft);assert.equal(sent.length,1);assert.equal(sent[0][0],details.id);assert.equal(sent[0][1],read.etag);assert.equal(sent[0][3],proof.value.requestToken);
  assert.equal(states.at(-1).kind,action==='edit'?'updated':'replaced');assert.equal(states.at(-1).expires,now+60000);
  await owner[action](action==='edit'?editDraft:replacementDraft);assert.equal(sent.length,1);
  if(action==='replace'){owner.dismiss();assert.equal(states.at(-1).kind,'details');assert.equal('secret' in states.at(-1),false);}
  owner.suspend();assert.equal(states.at(-1).outcome,action==='edit'?'updated':'replaced');owner.dispose();owner.open(action);await owner[action](action==='edit'?editDraft:replacementDraft);
 }
 const {owner,states}=setup(t);owner.open('edit');owner.cancelForm();owner.newForm();await owner.create(draft);owner.open('replace');assert.equal('secret' in states.at(-1),false);assert.equal(states.at(-1).expires,now+60000);owner.cancelForm();assert.equal('secret' in states.at(-1),false);
 const ro=setup(t,{details:async()=>({status:200,value:{...details,editable:false,enabled:null,profile:null,credential:null,redirectUris:[]}})});await ro.owner.details(details.id);ro.owner.open('edit');assert.equal(ro.states.at(-1).kind,'details');
});

test('Given_update_preflight_or_dispatch_failure_When_reported_Then_action_and_uncertainty_are_bounded_without_retry',async t=>{
 for(const action of ['edit','replace'])for(const phase of ['token',action])for(const failure of [{status:401},{status:403},{status:404},{status:400},{status:409},{status:412},{status:428},{status:503},{status:200,value:null},{status:200,value:{requestToken:3}},{status:200,value:{requestToken:'bad\n'}},'throw']){
  let sends=0;const {owner,states}=await updateSetup(t,action,{[phase]:async()=>{sends++;if(failure==='throw')throw new Error(secret);return failure}});
  await owner[action](action==='edit'?editDraft:replacementDraft);
  assert.equal(states.at(-1).kind,'problem');assert.equal(states.at(-1).outcome,phase==='token'?'not-sent':'unknown');assert.deepEqual(states.at(-1).target,{id:details.id,action});
  assert.equal(JSON.stringify(states.at(-1)).includes(secret),false);await owner[action](action==='edit'?editDraft:replacementDraft);assert.equal(sends,1);
  if ([409, 412, 428].includes(failure.status)) {
   assert.equal(states.at(-1).reason, failure.status === 409 ? 'conflict' : 'stale');
   const help = renderToStaticMarkup(createElement(ProblemView, {state:states.at(-1),reload() {}}));
   if (action === 'edit') {
    assert.match(help, /compare them with your intended changes/);
    assert.match(help, /Your draft will not be reapplied/);
    assert.match(help, phase === 'token' ? /No edit request/ : /Your changes may have been saved/);
    for (const value of [editDraft.displayName, editDraft.redirectUris, secret]) assert.equal(help.includes(value), false);
   }
   await owner.details(details.id);
   assert.equal(states.at(-1).kind,'details');
   assert.deepEqual(states.at(-1).details,details);
   assert.equal(sends,1);
  }
  owner.dispose();
 }
});

test('Given_update_in_flight_When_original_deadline_or_owner_changes_Then_no_late_mutation_or_secret_survives',async t=>{
 for(const action of ['edit','replace'])for(const phase of ['token',action])for(const boundary of ['deadline','session','suspend','dispose','authority','list']){
  let clock=now;const pending=deferred();const {owner,states,sent}=await updateSetup(t,action,{[phase]:()=>pending.promise},()=>clock);
  const work=owner[action](action==='edit'?editDraft:replacementDraft);await Promise.resolve();
  if(boundary==='deadline')clock=now+60000;else if(boundary==='session')clock=session.expires;else if(boundary==='authority')owner.authorize({kind:'anonymous'});else owner[boundary]();
  const count=states.length;pending.resolve(phase==='token'?proof:action==='edit'?editResult:replacementResult);await work;
  assert.equal('secret' in states.at(-1),false);if(!['deadline','session'].includes(boundary))assert.equal(states.length,count);else assert.equal(states.at(-1).reason,boundary==='deadline'?'display-expired':'expired');
  if(phase==='token')assert.equal(sent.length,0);owner.dispose();
 }
 let clock=now;const item=await updateSetup(t,'replace',{},()=>clock);clock=now+60000;await item.owner.replace(replacementDraft);assert.equal(item.states.at(-1).reason,'display-expired');assert.equal(item.sent.length,0);
});

test('Given_replacement_expiry_and_crypto_wait_When_the_boundary_passes_Then_original_deadlines_still_control_output',async t=>{
 let clock=now;const proofWait=deferred();const item=await updateSetup(t,'replace',{token:()=>proofWait.promise},()=>clock);
 const work=item.owner.replace({confirmed:true,credentialExpiresAt:'2026-11-01T12:00:20Z'});clock=now+20000;proofWait.resolve(proof);await work;assert.equal(item.sent.length,0);assert.equal(item.states.at(-1).reason,'invalid');
 for(const action of ['edit','replace']){
  clock=now;const item=await updateSetup(t,action,{},()=>clock),original=crypto.subtle.digest,pending=deferred();let entered=false;
  crypto.subtle.digest=function(...args){entered=true;return pending.promise.then(()=>original.apply(this,args))};
  try{const work=item.owner[action](action==='edit'?editDraft:replacementDraft);while(!entered)await Promise.resolve();clock=now+60000;pending.resolve();await work;assert.equal(item.states.at(-1).reason,'display-expired');assert.equal(item.states.at(-1).outcome,'unknown');assert.equal('secret' in item.states.at(-1),false);}finally{crypto.subtle.digest=original;item.owner.dispose();}
 }
 clock=now;const short={...replacementDraft,credentialExpiresAt:'2026-11-01T12:00:20Z'};
 const last=await updateSetup(t,'replace',{replace:async()=>({...replacementResult,value:{...replacementResult.value,application:{...details,credential:{...details.credential,expiresAt:short.credentialExpiresAt}}}})},()=>clock);
 await last.owner.replace(short);assert.equal(last.states.at(-1).expires,now+20000);clock=now+20000;last.owner.checkDeadline();assert.equal(last.states.at(-1).outcome,'replaced');assert.equal('secret' in last.states.at(-1),false);
});

test('Given_generated_update_transport_When_dispatched_Then_opaque_target_strong_version_and_CSRF_are_exact',async()=>{
 const original=globalThis.fetch;globalThis.window={location:{origin:'https://bff.example.test'}};const requests=[];
 globalThis.fetch=async request=>{requests.push(request);return new Response(JSON.stringify(request.method==='PUT'?editResult.value:replacementResult.value),{status:200,headers:{...headers,etag:editResult.etag}})};
 try{const client=editorClient(),signal=new AbortController().signal;
  assert.deepEqual(await client.edit('opaque /?id',read.etag,editInput,proof.value.requestToken,signal),editResult);
  assert.deepEqual(await client.replace('opaque /?id',read.etag,replacementDraft,proof.value.requestToken,signal),replacementResult);
  assert.equal(new URL(requests[0].url).pathname,'/bff/api/v1/applications/opaque%20%2F%3Fid');assert.equal(requests[0].method,'PUT');assert.equal(new URL(requests[1].url).pathname,'/bff/api/v1/applications/opaque%20%2F%3Fid/secret-replacements');assert.equal(requests[1].method,'POST');
  for(const request of requests){assert.equal(request.headers.get('If-Match'),read.etag);assert.equal(request.headers.get('X-CSRF-TOKEN'),proof.value.requestToken);assert.equal(request.credentials,'same-origin');assert.equal(request.redirect,'error');assert.equal(request.cache,'no-store');assert.equal(request.headers.has('authorization'),false);}
  assert.deepEqual(await requests[0].json(),editInput);assert.deepEqual(await requests[1].json(),replacementDraft);
  await assert.rejects(()=>client.edit('..',read.etag,editInput,'proof',signal));await assert.rejects(()=>client.replace('antiforgery',read.etag,replacementDraft,'proof',signal));assert.equal(requests.length,2);
 }finally{globalThis.fetch=original;delete globalThis.window;}
});

test('Given_update_views_When_rendered_Then_confirmation_immutable_identity_and_explicit_recovery_are_accessible',()=>{
 for(const action of ['edit','replace']){
  const html=renderToStaticMarkup(createElement(UpdateForm,{details,action,edit:async()=>({}),replace:async()=>({}),cancel:()=>{}}));
  assert.ok(html.includes('Client ID (cannot be changed)'));assert.equal(html.includes('id="editor-clientId"'),false);
  assert.equal(html.includes('id="editor-displayName"'),action==='edit');assert.equal(html.includes('id="editor-credentialExpiresAt"'),action==='replace');
  if(action==='replace'){assert.ok(html.includes('for="editor-confirmed"'));assert.ok(html.includes('type="checkbox"'));assert.equal(html.includes('checked=""'),false);assert.ok(html.includes('stop working immediately'));}
  for(const outcome of ['not-sent','unknown','updated','replaced']){
   const problem=renderToStaticMarkup(createElement(ProblemView,{state:{kind:'problem',reason:'stale',outcome,target:{id:details.id,action}},reload:()=>{}}));
   assert.ok(problem.includes('Reload current details'));assert.ok(problem.includes('Your draft will not be reapplied'));assert.equal(problem.includes('may have been created'),false);assert.equal(problem.includes(secret),false);
  }
 }
 const registration={...details, redirectUris:[...details.redirectUris,'https://other.example/exact']};
 const markup=renderToStaticMarkup(createElement(DetailsView,{details:registration,secret,dismiss:()=>{}}));
 assert.doesNotMatch(markup, /<a[ >]|\/connect\/par/);
 const pushed = renderToStaticMarkup(createElement(DetailsView, {
   details: { ...registration, requirePar: true, enabled: false }, secret, dismiss() {}
 }));
 const guide = pushed.match(/<details[^>]*>([\s\S]+?)<\/details>/)[1];
 assert.ok(guide.startsWith('<summary>Client integration settings</summary>'));
 for (const message of ['disabled', '/connect/par', 'HTTP Basic', 'PKCE S256', 'Omit client_id',
   '/connect/authorize', 'only client_id and the returned request_uri', 'Never replay']) assert.ok(guide.includes(message), message);
 assert.equal(guide.includes(secret), false);
 assert.doesNotMatch(guide, /private_key_jwt|client_credentials|<a[ >]/);
 assert.equal(pushed.split(secret).length, 2);
 const integration=markup.match(/<pre class="integration-example">([^<]+)<\/pre>/);
 assert.ok(integration);
 const config=JSON.parse(integration[1].replaceAll('&quot;','"').replaceAll('&lt;','<').replaceAll('&gt;','>'));
 assert.deepEqual(config,{client_id:registration.clientId,redirect_uris:registration.redirectUris,response_types:['code'],
   token_endpoint_auth_method:'client_secret_basic',code_challenge_method:'S256',scope:'openid',client_secret:'<read from your server-side secret store>'});
 for(const retired of [true,false])assert.doesNotMatch(renderToStaticMarkup(createElement(DetailsView,{details:{...details,editable:false,retired},dismiss:()=>{}})),/Client integration settings/);
 const html=renderToStaticMarkup(createElement(DetailsView,{details,dismiss:()=>{},edit:()=>{},replace:()=>{}}));assert.ok(html.includes('Edit application'));assert.ok(html.includes('Replace secret'));assert.equal(html.includes('not yet available'),false);
 const errors=validateReplacement({confirmed:false,credentialExpiresAt:''},now).errors;
 const fields=renderToStaticMarkup(createElement(CreateFields,{draft,errors,mode:'replace',setDraft:()=>{},summary:{current:null}}));assert.ok(fields.includes('href="#editor-confirmed"'));assert.ok(fields.includes('Confirm replacement'));
});


test('Given_completed_replacement_When_secret_is_dismissed_then_page_hidden_Then_recovery_preserves_known_commit_and_recent_MFA_guidance',async t=>{
 const {owner,states}=await updateSetup(t,'replace');await owner.replace(replacementDraft);assert.ok(states.some(state => state.kind === 'working' && state.operation === 'replace'));owner.dismiss();owner.suspend();
 assert.equal(states.at(-1).outcome,'replaced');assert.equal('secret' in states.at(-1),false);
 const hidden=renderToStaticMarkup(createElement(ProblemView,{state:states.at(-1)}));assert.ok(hidden.includes('secret was replaced'));assert.equal(hidden.includes('No secret replacement request'),false);
 const forbidden=renderToStaticMarkup(createElement(ProblemView,{state:{kind:'problem',reason:'forbidden',outcome:'unknown',target:{id:details.id,action:'replace'}}}));
 assert.ok(forbidden.includes('current credential permission and a recent MFA sign-in'));assert.ok(forbidden.includes('href="/bff/login"'));assert.equal(forbidden.includes('Your current permissions do not allow'),false);
 owner.newForm();owner.suspend();assert.equal(states.at(-1).outcome,'not-sent');
});

const lifecycleInput={reason:'maintenance',confirm:true};
const lifecycleResult=enabled=>({status:200,value:{...details,enabled},etag:read.etag.replace('-1"','-2"')});
async function lifecycleSetup(t,enabled=false,overrides={},clock=()=>now){
 const sent=[];const item=setup(t,{details:async()=>({...read,value:{...details,enabled:!enabled}}),lifecycle:async(...args)=>{sent.push(args);return lifecycleResult(enabled)},...overrides},clock);
 await item.owner.details(details.id);item.owner.open(enabled?'enable':'disable');return {...item,sent};
}

test('Given_lifecycle_response_When_state_version_or_preserved_fields_drift_Then_only_exact_successor_is_accepted',async()=>{
 for(const enabled of [false,true]){
  const base=await observe({...read,value:{...details,enabled:!enabled}},details.id,now),result=lifecycleResult(enabled);
  assert.ok(await lifecycleChanged(result,base,enabled,now));
  for(const changed of [{status:503},{etag:read.etag},{value:{...result.value,enabled:!enabled}},{value:{...result.value,enabled:null}},{value:{...result.value,displayName:'changed'}},{value:{...result.value,redirectUris:['https://other.example/callback']}},{value:{...result.value,credential:{...details.credential,issuedAt:'2026-10-01T00:00:00Z'}}},{value:{...result.value,credential:{...details.credential,expiresAt:'2031-01-01T00:00:00Z'}}}])assert.equal(await lifecycleChanged({...result,...changed},base,enabled,now),null);
  assert.equal(await lifecycleChanged(result,{...base,details:{...base.details,enabled}},enabled,now),null);
 }
 for(const enabled of [null,undefined,'true',1])assert.equal(await observe({...read,value:{...details,enabled}},details.id,now),null);
 assert.equal(await created({...success,value:{...success.value,application:{...details,enabled:false}}},input,now),null);
 const base=await observe(read,details.id,now);
 assert.equal(await edited({...editResult,value:{...editResult.value,enabled:false}},base,editInput,now),null);
 assert.equal(await replaced({...replacementResult,value:{...replacementResult.value,application:{...replacementResult.value.application,enabled:false}}},base,replacementDraft,now),null);
});

test('Given_lifecycle_form_When_confirmation_or_reason_is_invalid_Then_no_request_is_sent_and_cancel_preserves_original_details',async t=>{
 for(const enabled of [false,true]){
  const {owner,states,calls,sent}=await lifecycleSetup(t,enabled);
  assert.equal(states.at(-1).kind,enabled?'enable-form':'disable-form');
  assert.deepEqual(Object.keys(await owner.lifecycle({reason:'unknown',confirm:false})).sort(),['confirmed','reason']);
  for(const confirm of [false,undefined,1,'true'])assert.ok((await owner.lifecycle({...lifecycleInput,confirm})).confirmed);
  for(const reason of ['','Maintenance',' maintenance','maintenance ','unexpected'])assert.ok((await owner.lifecycle({...lifecycleInput,reason})).reason);
  assert.equal(calls.token,0);assert.equal(sent.length,0);owner.cancelForm();assert.equal(states.at(-1).kind,'details');assert.equal(states.at(-1).details.enabled,!enabled);assert.equal(states.at(-1).expires,now+60000);
  await owner.lifecycle(lifecycleInput);assert.equal(sent.length,0);owner.dispose();await owner.lifecycle(lifecycleInput);
 }
});

test('Given_confirmed_lifecycle_change_When_submitted_twice_Then_one_frozen_request_and_no_secret_are_published',async t=>{
 for(const enabled of [false,true])for(const reason of ['maintenance','security','configuration']){
  const delayed=deferred();const {owner,states,sent}=await lifecycleSetup(t,enabled,{token:()=>delayed.promise});
  const input={reason,confirm:true};const work=owner.lifecycle(input);input.reason='tampered';await owner.lifecycle(lifecycleInput);delayed.resolve(proof);await work;
  assert.equal(sent.length,1);assert.deepEqual(sent[0].slice(0,5),[details.id,read.etag,{reason,confirm:true},enabled,proof.value.requestToken]);
  assert.equal(states.at(-1).kind,'updated');assert.equal(states.at(-1).details.enabled,enabled);assert.equal(states.at(-1).statusAction,enabled?'enable':'disable');assert.equal(states.at(-1).expires,now+60000);assert.equal('secret' in states.at(-1),false);
  await owner.lifecycle(lifecycleInput);assert.equal(sent.length,1);
 }
});

test('Given_uncertain_lifecycle_result_When_reload_fails_then_succeeds_Then_uncertainty_survives_without_resubmitting',async t=>{
 for(const enabled of [false,true])for(const failure of ['status','throw','shape']){
  let reads=0,sends=0;
  const {owner,states}=await lifecycleSetup(t,enabled,{lifecycle:async()=>{sends++;return {status:503}},details:async()=>{
   reads++;if(reads===2){if(failure==='throw')throw new Error('private failure');return failure==='status'?{status:503}:{status:200,value:{}};}
   return {...read,value:{...details,enabled:reads===1?!enabled:enabled}};
  }});
  await owner.lifecycle(lifecycleInput);assert.equal(states.at(-1).outcome,'unknown');await owner.details(details.id);
  assert.equal(states.at(-1).outcome,'unknown');assert.deepEqual(states.at(-1).target,{id:details.id,action:enabled?'enable':'disable'});
  const html=renderToStaticMarkup(createElement(ProblemView,{state:states.at(-1)}));assert.ok(html.includes('application status may have changed'));assert.ok(html.includes('Reload current details'));assert.equal(html.includes('No creation request'),false);
  await owner.lifecycle(lifecycleInput);await owner.details(details.id);assert.equal(states.at(-1).kind,'details');assert.equal(states.at(-1).details.enabled,enabled);assert.equal(sends,1);assert.equal(reads,3);
 }
});

test('Given_lifecycle_wait_When_original_deadline_or_session_changes_Then_late_output_cannot_restore_authority',async t=>{
 for(const enabled of [false,true])for(const phase of ['token','lifecycle'])for(const boundary of ['deadline','session','suspend','dispose','authority','list']){
  let clock=now;const pending=deferred();const {owner,states,sent}=await lifecycleSetup(t,enabled,{[phase]:()=>pending.promise},()=>clock);
  const work=owner.lifecycle(lifecycleInput);await Promise.resolve();
  if(boundary==='deadline')clock=now+60000;else if(boundary==='session')clock=session.expires;else if(boundary==='authority')owner.authorize({kind:'anonymous'});else owner[boundary]();
  const count=states.length;pending.resolve(phase==='token'?proof:lifecycleResult(enabled));await work;
  assert.equal('details' in states.at(-1),false);if(['deadline','session'].includes(boundary))assert.equal(states.at(-1).reason,boundary==='deadline'?'display-expired':'expired');else assert.equal(states.length,count);
  if(phase==='token')assert.equal(sent.length,0);owner.dispose();
 }
});

test('Given_generated_lifecycle_transport_When_dispatched_Then_both_fixed_POST_routes_keep_exact_version_and_native_CSRF',async()=>{
 const original=globalThis.fetch;globalThis.window={location:{origin:'https://bff.example.test'}};const requests=[];
 globalThis.fetch=async request=>{requests.push(request);return new Response(JSON.stringify(lifecycleResult(request.url.endsWith('/enable')).value),{status:200,headers:{...headers,etag:lifecycleResult(false).etag}})};
 try{const client=editorClient(),signal=new AbortController().signal;
  for(const enabled of [false,true]){
   assert.deepEqual(await client.lifecycle('opaque /?id',read.etag,lifecycleInput,enabled,proof.value.requestToken,signal),lifecycleResult(enabled));
   const request=requests.at(-1);assert.equal(new URL(request.url).pathname,`/bff/api/v1/applications/opaque%20%2F%3Fid/${enabled?'enable':'disable'}`);assert.equal(request.method,'POST');
   assert.equal(request.headers.get('If-Match'),read.etag);assert.equal(request.headers.get('X-CSRF-TOKEN'),proof.value.requestToken);assert.equal(request.headers.has('authorization'),false);assert.equal(request.credentials,'same-origin');assert.equal(request.redirect,'error');assert.equal(request.cache,'no-store');assert.deepEqual(await request.json(),lifecycleInput);
  }
  await assert.rejects(()=>client.lifecycle('..',read.etag,lifecycleInput,false,'proof',signal));assert.equal(requests.length,2);
 }finally{globalThis.fetch=original;delete globalThis.window;}
});

test('Given_lifecycle_views_When_rendered_Then_state_expiry_effects_confirmation_and_MFA_recovery_are_explicit',()=>{
 for(const enabled of [false,true]){
  const html=renderToStaticMarkup(createElement(LifecycleForm,{details,enabled,submit:async()=>({}),cancel:()=>{}}));
  assert.ok(html.includes('for="lifecycle-reason"'));assert.ok(html.includes('for="lifecycle-confirm"'));assert.ok(html.includes('type="checkbox"'));assert.equal(html.includes('checked=""'),false);assert.equal((html.match(/<option /g)||[]).length,3);assert.equal(html.includes('textarea'),false);
  assert.match(html,/aria-describedby="lifecycle-effect"/);
  const review=profile=>renderToStaticMarkup(createElement(LifecycleForm,{details:{...details,profile,credential:profile==='managed-device-v1'?null:details.credential},enabled,submit:async()=>({}),cancel:()=>{}}));
  assert.doesNotMatch(review('managed-device-v1'),/secret|public key|<time/);
  const service=review('managed-machine-key-v1');
  assert.doesNotMatch(service,/sign-ins|secret/);
  assert.match(service,enabled?/public key’s expiry/:/New token issuance will stop/);
  if(enabled){assert.ok(service.includes(details.credential.expiresAt));assert.match(review('managed-web-key-v1'),/Expired credentials cannot authenticate/);}
  assert.ok(html.includes(enabled?'does not extend the secret’s expiry':'Existing grants are not revoked'));
  const view=renderToStaticMarkup(createElement(DetailsView,{details:{...details,enabled},dismiss:()=>{}}));assert.ok(view.includes(enabled?'Disable application':'Re-enable application'));assert.ok(view.includes(enabled?'<dd>Enabled</dd>':'<dd>Disabled</dd>'));
  for(const outcome of ['not-sent','unknown']){
   const problem=renderToStaticMarkup(createElement(ProblemView,{state:{kind:'problem',reason:'forbidden',outcome,target:{id:details.id,action:enabled?'enable':'disable'}}}));
   assert.ok(problem.includes('current lifecycle permission and a recent MFA sign-in'));assert.ok(problem.includes('href="/bff/login"'));assert.equal(problem.includes('undisplayed secret'),false);assert.ok(problem.includes(outcome==='unknown'?'application status may have changed':'No lifecycle request'));
  }
 }
});

const cloneDraft={confirmed:true,clientId:'separate-client',displayName:'Separate client',credentialExpiresAt:'2030-01-01T00:00:00Z'};
const clonedDetails={...details,id:'clone-id',clientId:cloneDraft.clientId,displayName:cloneDraft.displayName,enabled:false};
const cloneSuccess={status:201,value:{application:clonedDetails,clientSecret:secret},etag:tag(clonedDetails.id)};
const scopeRead={status:200,value:{applicationId:details.id,scopes:['email'],expiresAt:details.expiresAt},etag:read.etag};
const cloneBase={details,expires:now+60000,etag:read.etag};
function cloneSetup(t,overrides={},clock=()=>now){return setup(t,{scopes:async()=>scopeRead,clone:async()=>cloneSuccess,...overrides},clock)}

test('Given_clone_confirmation_When_validated_Then_only_new_identity_and_expiry_are_sent',()=>{
 assert.deepEqual(validateClone(cloneDraft,details,now),{input:cloneDraft,errors:{}});
 for(const confirmed of [false,null,1,'true'])assert.ok(validateClone({...cloneDraft,confirmed},details,now).errors.confirmed);
 assert.ok(validateClone({...cloneDraft,clientId:details.clientId},details,now).errors.clientId);
 assert.ok(validateClone({...cloneDraft,clientId:''},details,now).errors.clientId);
});
test('Given_clone_output_When_identity_state_or_configuration_is_substituted_Then_only_exact_disabled_destination_is_accepted',async()=>{
 assert.equal((await cloned(cloneSuccess,cloneBase,cloneDraft,now)).secret,secret);
 const sameId={...cloneDraft,clientId:details.clientId};
 assert.equal(await cloned({...cloneSuccess,value:{...cloneSuccess.value,application:{...clonedDetails,clientId:details.clientId}}},cloneBase,sameId,now),null);
 assert.equal(await cloned(cloneSuccess,cloneBase,{...cloneDraft,confirmed:1},now),null);
 const pushBase={...cloneBase,details:{...cloneBase.details,requirePar:true}};
 assert.equal(await cloned(cloneSuccess,pushBase,cloneDraft,now),null);
 assert.equal((await cloned({...cloneSuccess,value:{...cloneSuccess.value,application:{...clonedDetails,requirePar:true}}},pushBase,cloneDraft,now)).details.requirePar,true);
 for(const result of [{...cloneSuccess,status:200},{...cloneSuccess,value:null},{...cloneSuccess,value:{...cloneSuccess.value,clientSecret:'bad'}},{...cloneSuccess,value:{...cloneSuccess.value,clientSecret:secret.slice(0,-2)+'B='}},{...cloneSuccess,etag:tag(clonedDetails.id).replace('-1"','-2"')}]) assert.equal(await cloned(result,cloneBase,cloneDraft,now),null);
 for(const changed of [{...clonedDetails,id:details.id},{...clonedDetails,enabled:true},{...clonedDetails,editable:false},{...clonedDetails,clientId:'foreign'},{...clonedDetails,displayName:'foreign'},{...clonedDetails,redirectUris:['https://foreign.example/callback']},{...clonedDetails,credential:{...clonedDetails.credential,expiresAt:'2031-01-01T00:00:00Z'}}]) assert.equal(await cloned({...cloneSuccess,value:{...cloneSuccess.value,application:changed},etag:tag(changed.id)},cloneBase,cloneDraft,now),null);
 assert.equal(await cloned(cloneSuccess,{...cloneBase,expires:now},cloneDraft,now),null);
 assert.equal(await cloned(cloneSuccess,{...cloneBase,details:{...details,editable:false}},cloneDraft,now),null);
 assert.equal(await cloned(cloneSuccess,cloneBase,{...cloneDraft,confirmed:false},now),null);
 const expired='2026-11-01T11:59:59Z';assert.equal(await cloned({...cloneSuccess,value:{...cloneSuccess.value,application:{...clonedDetails,credential:{issuedAt:'2026-11-01T11:00:00Z',expiresAt:expired}}}},cloneBase,{...cloneDraft,credentialExpiresAt:expired},now),null);
});
test('Given_current_source_preview_When_cloning_twice_Then_one_frozen_request_and_new_secret_are_published',async t=>{
 let posts=0;const gate=deferred();const {owner,states}=cloneSetup(t,{clone:async(id,etag,body,csrf)=>{posts++;assert.equal(id,details.id);assert.equal(etag,read.etag);assert.deepEqual(body,cloneDraft);assert.equal(csrf,proof.value.requestToken);return gate.promise}});
 await owner.clone(cloneDraft);await owner.openClone();await owner.details(details.id);await owner.openClone();assert.equal(states.at(-1).kind,'clone-form');assert.deepEqual(states.at(-1).scopes,['email']);
 assert.ok((await owner.clone({...cloneDraft,clientId:details.clientId})).clientId);assert.equal(posts,0);
 assert.ok((await owner.clone({...cloneDraft,confirmed:false})).confirmed);owner.cancelForm();assert.equal(states.at(-1).kind,'details');await owner.openClone();
 const first=owner.clone(cloneDraft);await new Promise(resolve=>setImmediate(resolve));await owner.clone(cloneDraft);assert.equal(posts,1);gate.resolve(cloneSuccess);await first;
 assert.equal(states.at(-1).kind,'cloned');assert.equal(states.at(-1).secret,secret);owner.dismiss();assert.equal(states.at(-1).details.id,clonedDetails.id);assert.equal(JSON.stringify(states.at(-1)).includes(secret),false);owner.suspend();assert.equal(states.at(-1).outcome,'cloned');owner.dispose();await owner.openClone();await owner.clone(cloneDraft);
});
test('Given_clone_preview_When_read_fails_or_source_version_changes_Then_no_clone_form_or_request_survives',async t=>{
 for(const result of [{status:403},{status:200,value:null},{...scopeRead,etag:read.etag.replace('-1"','-2"')}]){
  const {owner,states}=cloneSetup(t,{scopes:async()=>result});await owner.details(details.id);await owner.openClone();assert.equal(states.at(-1).kind,'problem');assert.equal(states.at(-1).outcome,'not-sent');owner.dispose();
 }
 const failure=cloneSetup(t,{scopes:async()=>{throw Error('unavailable')}});await failure.owner.details(details.id);await failure.owner.openClone();assert.equal(failure.states.at(-1).reason,'unavailable');
 const pending=deferred();const stale=cloneSetup(t,{scopes:()=>pending.promise});await stale.owner.details(details.id);const wait=stale.owner.openClone();stale.owner.suspend();pending.resolve(scopeRead);await wait;assert.equal(stale.states.at(-1).reason,'cleared');
});
test('Given_clone_dispatch_When_output_is_unknown_or_hidden_Then_no_retry_or_secret_replay_occurs',async t=>{
 for(const result of [{status:403},{status:503},{status:201,value:null}]){
  let posts=0;const {owner,states}=cloneSetup(t,{clone:async()=>{posts++;return result}});await owner.details(details.id);await owner.openClone();await owner.clone(cloneDraft);assert.equal(states.at(-1).outcome,'unknown');assert.equal(states.at(-1).target.clientId,cloneDraft.clientId);await owner.clone(cloneDraft);assert.equal(posts,1);owner.dispose();
 }
 const pending=deferred();const {owner,states}=cloneSetup(t,{clone:()=>pending.promise});await owner.details(details.id);await owner.openClone();const waiting=owner.clone(cloneDraft);await new Promise(resolve=>setImmediate(resolve));owner.suspend();pending.resolve(cloneSuccess);await waiting;assert.equal(states.at(-1).outcome,'unknown');assert.equal(JSON.stringify(states.at(-1)).includes(secret),false);
});
test('Given_generated_clone_transport_When_dispatched_Then_source_path_precondition_and_native_CSRF_are_fixed',async()=>{
 const originalFetch=globalThis.fetch, originalWindow=globalThis.window;const sent=[];globalThis.window={location:{origin:'https://bff.example.test'}};
 globalThis.fetch=async request=>{sent.push(request);return new Response(JSON.stringify(request.method==='GET'?scopeRead.value:cloneSuccess.value),{status:request.method==='GET'?200:201,headers})};
 try{const client=editorClient();const signal=new AbortController().signal;await client.scopes('source /!',signal);await client.clone('source /!',read.etag,cloneDraft,proof.value.requestToken,signal);
  assert.equal(sent[0].url,'https://bff.example.test/bff/api/v1/applications/source%20%2F%21/scopes');assert.equal(sent[1].url,'https://bff.example.test/bff/api/v1/applications/source%20%2F%21/clone');assert.equal(sent[1].headers.get('if-match'),read.etag);assert.equal(sent[1].headers.get('x-csrf-token'),proof.value.requestToken);assert.deepEqual(await sent[1].json(),cloneDraft);
 }finally{globalThis.fetch=originalFetch;globalThis.window=originalWindow}
});
test('Given_clone_views_When_rendered_Then_configuration_confirmation_disabled_state_and_recovery_are_explicit',()=>{
 const form=renderToStaticMarkup(createElement(CloneForm,{base:{...cloneBase,scopes:['email']},submit:async()=>({}),cancel:()=>{}}));assert.match(form,/starts disabled/);assert.match(form,/email/);assert.match(form,/readOnly=""/);assert.match(form,/editor-confirmed/);
 assert.match(form,/callbacks are read-only/);assert.doesNotMatch(form,/One exact HTTPS URL per line/);
 assert.match(form,/id="editor-confirmed"[^>]*required=""[^>]*aria-describedby="clone-warning"/);
 const review=renderToStaticMarkup(createElement(CloneForm,{base:{...cloneBase,details:{...details,requirePar:true,postLogoutRedirectUri:'https://app.example/logout'},scopes:[]},submit:async()=>({}),cancel:()=>{}}));
 assert.match(review,/omit the sign-out return URL/);assert.match(review,/pushed authorization requests/);assert.doesNotMatch(review,/editor-postLogoutRedirectUri/);
 const empty=renderToStaticMarkup(createElement(CloneForm,{base:{...cloneBase,scopes:[]},submit:async()=>({}),cancel:()=>{}}));assert.match(empty,/No additional scopes/);
 const problem=renderToStaticMarkup(createElement(ProblemView,{state:{kind:'problem',reason:'forbidden',outcome:'unknown',target:{id:details.id,action:'clone',clientId:cloneDraft.clientId}}}));assert.match(problem,/recent MFA/);assert.match(problem,/Check the applications list/);assert.doesNotMatch(problem,/>Reload current details</);
 assert.match(problem,/<bdi>separate-client<\/bdi>/);
 const unsent=renderToStaticMarkup(createElement(ProblemView,{state:{kind:'problem',reason:'stale',outcome:'not-sent',target:{id:details.id,action:'clone'}}}));
 assert.match(unsent,/No clone request was sent/);assert.match(unsent,/>Reload current details</);
 const known=renderToStaticMarkup(createElement(ProblemView,{state:{kind:'problem',reason:'cleared',outcome:'cloned'}}));assert.match(known,/application was cloned/);
});

const retirementJobId='f27bf8d2-84a7-4fc6-a6ce-309521a0976b';
const retirementKey='bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb';
const retiredAt='2026-11-01T12:00:00Z';
const retiredDetails={...details,editable:false,enabled:false,retired:true,retirement:{jobId:retirementJobId,retiredAt}};
const retiredVersion=tag(details.id).replace('-1"','-2"');
const retirementJob={id:retirementJobId,applicationId:details.id,version:tag(retirementJobId),state:'queued',failure:'none',authorizationCount:'0',tokenCount:'0',createdAt:retiredAt,updatedAt:retiredAt,expiresAt:details.expiresAt};
const retirementResponse={status:202,value:{applicationId:details.id,applicationVersion:retiredVersion,retiredAt,requestKey:retirementKey,job:retirementJob},etag:retirementJob.version,location:`/bff/api/v1/applications/${details.id}/grant-revocations/${retirementJobId}`};

test('Given terminal details When observed Then retirement identity chronology and immutable version remain distinct from protected registrations',async()=>{
 const good={status:200,value:retiredDetails,etag:retiredVersion};
 assert.equal((await observe(good,details.id,now)).details.retired,true);
 for(const patch of [{retired:'true'},{editable:true},{enabled:true},{retirement:null},{retirement:{}},{retirement:{jobId:'bad',retiredAt}},{retirement:{jobId:'00000000-0000-0000-0000-000000000000',retiredAt}},{retirement:{jobId:retirementJobId,retiredAt:'2026-11-01T11:59:59Z'}},{retirement:{jobId:retirementJobId,retiredAt:'2026-11-01T12:00:01Z'}},{retirement:{jobId:retirementJobId,retiredAt:'2026-11-01T12:00:00.001Z'}},{credential:null}])assert.equal(await observe({...good,value:{...retiredDetails,...patch}},details.id,now),null);
 assert.equal(await observe({...good,etag:tag(details.id)},details.id,now),null);
 assert.equal(await observe(good,details.id,now,input),null);
 assert.equal(await observe({...read,value:{...details,retirement:retiredDetails.retirement}},details.id,now),null);
 const readonly={...details,editable:false,enabled:null,profile:null,credential:null,redirectUris:[],retirement:retiredDetails.retirement};
 assert.equal(await observe({status:200,value:readonly},details.id,now),null);
});

test('Given retirement acceptance When observed Then exact key terminal successor job and location are required',async()=>{
 const base=await observe(read,details.id,now);
 const result=await retired(retirementResponse,base,retirementKey,now);
 assert.equal(result.details.retired,true);assert.equal(result.details.editable,false);assert.equal(result.details.enabled,false);
 assert.deepEqual(result.details.retirement,retiredDetails.retirement);assert.equal(result.etag,retiredVersion);
 for(const patch of [{status:200},{value:null},{etag:retiredVersion},{location:'/foreign'},...[
  {applicationId:'foreign'},{requestKey:retirementJobId},{applicationVersion:null},{applicationVersion:tag('foreign')},{applicationVersion:tag(details.id)},{applicationVersion:tag(details.id).replace('-1"','-3"')},
  {job:null},{job:{...retirementJob,applicationId:'foreign'}},{retiredAt:'2026-11-01T11:59:59Z'},{retiredAt:'2026-11-01T12:00:01Z',job:{...retirementJob,createdAt:'2026-11-01T12:00:01Z',updatedAt:'2026-11-01T12:00:01Z'}}
 ].map(value=>({value:{...retirementResponse.value,...value}}))])assert.equal(await retired({...retirementResponse,...patch},base,retirementKey,now),null);
 for(const patch of [{expires:now},{etag:null},{etag:tag('foreign')},{details:{...details,editable:false}},{details:{...details,retired:true}},{details:{...details,credential:{...details.credential,issuedAt:'2026-11-01T12:00:01Z'}}}])assert.equal(await retired(retirementResponse,{...base,...patch},retirementKey,now),null);
});

test('Given explicit retirement When confirmed cancelled or denied Then one intent and truthful recovery survive without automatic mutation',async t=>{
 const sends=[];const item=setup(t,{retire:async(...args)=>{sends.push(args);return {...retirementResponse,value:{...retirementResponse.value,requestKey:args[2]}}}});
 assert.deepEqual(await item.owner.retire({reason:'security',confirm:true}),{});
 await item.owner.details(details.id);item.owner.open('retire');assert.equal(item.states.at(-1).kind,'retire-form');
 item.owner.cancelForm();assert.equal(item.states.at(-1).kind,'details');assert.equal(sends.length,0);
 item.owner.open('retire');assert.ok((await item.owner.retire({reason:'security',confirm:false})).confirmed);
 assert.ok((await item.owner.retire({reason:'other',confirm:true})).reason);
 await item.owner.retire({reason:'security',confirm:true});assert.equal(sends.length,1);assert.equal(item.states.at(-1).details.retired,true);
 item.owner.open('enable');assert.equal(item.states.at(-1).kind,'updated');assert.equal(sends.length,1);
 item.owner.suspend();assert.equal(item.states.at(-1).outcome,'updated');assert.equal(item.states.at(-1).target.action,'retire');
 for(const status of [400,401,403,409,412,503]){
  const denied=setup(t,{retire:async()=>({status})});await denied.owner.details(details.id);denied.owner.open('retire');await denied.owner.retire({reason:'configuration',confirm:true});
  assert.equal(denied.states.at(-1).kind,'problem');assert.equal(denied.states.at(-1).target.action,'retire');
 }
 const failed=setup(t,{retire:async()=>{throw Error('lost committed response')}});await failed.owner.details(details.id);failed.owner.open('retire');await failed.owner.retire({reason:'maintenance',confirm:true});
 assert.equal(failed.states.at(-1).outcome,'unknown');await failed.owner.details(details.id);assert.equal(failed.states.at(-1).kind,'details');
});

test('Given retirement browser client When invoked Then canonical key precondition CSRF and fixed destination are sent once',async t=>{
 const oldWindow=globalThis.window,oldFetch=globalThis.fetch;globalThis.window={location:{origin:'https://bff.example.test'}};
 t.after(()=>{globalThis.window=oldWindow;globalThis.fetch=oldFetch});const requests=[];
 globalThis.fetch=async request=>{requests.push(request);return new Response(JSON.stringify(retirementResponse.value),{status:202,headers:{...headers,etag:retirementJob.version,location:retirementResponse.location}})};
 const result=await editorClient().retire(details.id,read.etag,retirementKey,{reason:'security',confirm:true},proof.value.requestToken,new AbortController().signal);
 assert.equal(requests.length,1);const request=requests[0];assert.equal(request.url,`https://bff.example.test/bff/api/v1/applications/${details.id}/retirement`);
 assert.equal(request.headers.get('Idempotency-Key'),retirementKey);assert.equal(request.headers.get('If-Match'),read.etag);assert.equal(request.headers.get('X-CSRF-TOKEN'),proof.value.requestToken);
 assert.deepEqual(await request.json(),{reason:'security',confirm:true});assert.equal(result.location,retirementResponse.location);assert.equal(result.status,202);
});

test('Given retirement forms and terminal views When rendered Then permanent effects retained navigation and offline limits are explicit',()=>{
 const form=renderToStaticMarkup(createElement(LifecycleForm,{details,enabled:false,retire:true,submit:async()=>({}),cancel:()=>{}}));
 for(const text of ['Retirement is permanent','client ID stays reserved','history is retained','cannot re-enable','Tokens validated offline','both application lifecycle','permanently retired with history retained','Permanently retire application'])assert.ok(form.includes(text),text);
 assert.match(form,/aria-describedby="lifecycle-identity lifecycle-effect"/);assert.match(form,/moves from the normal list/);
 const view=renderToStaticMarkup(createElement(DetailsView,{details:retiredDetails,dismiss:()=>{}}));
 assert.ok(view.includes('Permanently retired'));assert.ok(view.includes('cannot be re-enabled'));assert.ok(!view.includes('Edit application'));assert.ok(!view.includes('Clone application'));
 assert.match(view,/client ID stays reserved/);assert.doesNotMatch(view,/Re-enable application|Replace secret|Retire application/);
 for(const reason of ['unavailable','forbidden','expired','display-expired','conflict','stale']){
 const problem=renderToStaticMarkup(createElement(ProblemView,{state:{kind:'problem',reason,outcome:'unknown',target:{id:details.id,action:'retire'}},reload:()=>{}}));
 assert.ok(problem.includes('/retired-applications'));assert.ok(problem.includes('permanently retired'));assert.doesNotMatch(problem,/secret|Your draft|Revocation completed/);
 }
 const saved=renderToStaticMarkup(createElement(ProblemView,{state:{kind:'problem',reason:'cleared',outcome:'updated',target:{id:details.id,action:'retire'}}}));
 assert.match(saved,/Grant revocation was accepted/);assert.match(saved,/original revocation job/);assert.doesNotMatch(saved,/completed|may already|secret/);
 const notSent=renderToStaticMarkup(createElement(ProblemView,{state:{kind:'problem',reason:'forbidden',outcome:'not-sent',target:{id:details.id,action:'retire'}}}));assert.ok(notSent.includes('No retirement request'));
});

test('Given historical punctuation identity When retirement is accepted Then exact encoded job location preserves the opaque application',async()=>{
 const id="historical'identity",base={details:{...details,id},etag:tag(id),expires:now+60000};
 const response={...retirementResponse,value:{...retirementResponse.value,applicationId:id,applicationVersion:tag(id).replace('-1"','-2"'),job:{...retirementJob,applicationId:id}},location:`/bff/api/v1/applications/historical%27identity/grant-revocations/${retirementJobId}`};
 assert.equal((await retired(response,base,retirementKey,now)).details.id,id);
});

test('Given_a_native_registration_When_created_Then_the_exact_public_client_is_displayed_without_a_secret', async t => {
 const { input: native } = validateNative({ ...draft, credentialExpiresAt: '' });
 assert.deepEqual(native, { clientId: draft.clientId, displayName: draft.displayName, redirectUris: [draft.redirectUris] });
 const application = { ...details, profile: 'managed-native-v1', credential: null };
 const result = { status: 201, value: application, etag: read.etag };
 let submissions = 0;
 const { owner, states, calls } = setup(t, { createNative: async body => {
   submissions++;
   assert.deepEqual(body, native);
   return result;
 }});
 owner.newForm();
 await owner.create(draft, "native"); assert.equal(states.at(-1).registered, true);
 assert.equal(submissions, 1);
 assert.equal(calls.create, 0);
 assert.equal(states.at(-1).kind, 'details');
 owner.open('replace');
 await owner.openClone();
 assert.equal(states.at(-1).kind, 'details');
 const html = renderToStaticMarkup(createElement(DetailsView, { details: states.at(-1).details, dismiss: () => {} }));
 assert.ok(html.includes('Managed public native application'));
 assert.ok(html.includes('none') && html.includes(draft.redirectUris) && html.includes('S256'));
 assert.doesNotMatch(html, /client_secret|Replace secret|Clone application/);
 const base = states.at(-1);
 const nextTag = read.etag.replace('-1"', '-2"');
 const changed = { ...application, displayName: 'Renamed native' };
 assert.ok(await edited({ status: 200, value: changed, etag: nextTag }, base, { displayName: changed.displayName, redirectUris: changed.redirectUris }, now));
 const disabled = { status: 200, value: { ...application, enabled: false }, etag: nextTag };
 const inactive = await lifecycleChanged(disabled, base, false, now);
 assert.ok(inactive);
 const enabled = { status: 200, value: application, etag: read.etag.replace('-1"', '-3"') };
 assert.ok(await lifecycleChanged(enabled, inactive, true, now));
 const terminal = { ...application, editable: false, enabled: false, retired: true, retirement: { retiredAt: new Date(now).toISOString().replace('.000Z','Z'), jobId: '233e4567-e89b-42d3-a456-426614174000' } };
 assert.ok(await observe({ status: 200, value: terminal, etag: nextTag }, application.id, now));
 owner.suspend();
 assert.equal(states.at(-1).outcome, 'native-created');
 const lost = setup(t, { createNative: async () => { throw new Error('connection closed'); } });
 lost.owner.newForm();
 await lost.owner.create(draft, "native");
 assert.equal(lost.states.at(-1).outcome, 'native-unknown');
 for (const state of [states.at(-1), lost.states.at(-1)]) {
   const problem = renderToStaticMarkup(createElement(ProblemView, { state }));
   assert.doesNotMatch(problem, /replace|one-time secret|undisplayed secret/i);
 }
 let clock = now;
 const held = deferred();
 const pending = setup(t, { createNative: () => held.promise }, () => clock);
 pending.owner.newForm();
 const send = pending.owner.create(draft, "native");
 await Promise.resolve();
 clock = session.expires;
 pending.owner.checkDeadline();
 held.resolve(result);
 await send;
 assert.equal(pending.states.at(-1).outcome, 'native-unknown');
 assert.equal(pending.states.at(-1).reason, 'expired');
 for (const invalid of ['https://127.0.0.1/cb','https://[::1]/cb','https://app.localhost/cb','https://app/cb','myapp:/cb']) {
   assert.ok(validateNative({ ...draft, redirectUris: invalid }).errors.redirectUris);
 }
 for (const value of [details, { ...application, credential: details.credential }, { ...application, redirectUris: ['https://other.example/cb'] }, { ...application, clientSecret: secret }]) {
   assert.equal(await observe({ ...result, value }, null, now, native), null);
 }
});


test('Given_a_browser_registration_When_created_Then_separate_origins_and_callbacks_are_bound_without_a_secret', async t => {
 const origin = 'https://portal.example:8443';
 const browserDraft = { ...draft, origins: origin };
 const body = validateBrowser(browserDraft).input;
 assert.deepEqual(body, {clientId:draft.clientId, displayName:draft.displayName, redirectUris:[draft.redirectUris], origins:[origin]});
 for (const text of [origin+'/',origin+'/callback',origin+'?q=1','https://*.example','null','http://portal.example', 'https://portal.example:443', 'garbage']) assert.equal(browserOrigin(text),false);
 assert.ok(validateBrowser({...browserDraft, origins:[origin,origin].join('\n')}).errors.origins);
 assert.ok(validateBrowser({...browserDraft, clientId:'bad id'}).errors.clientId);
 const application={...details, profile:'managed-browser-v1', credential:null, origins:[origin]};
 const result={status:201,value:application,etag:read.etag};
 const {owner,states}=setup(t,{createBrowser: async input => {assert.deepEqual(input,body);return result;}});
 owner.newForm(); await owner.create(browserDraft,'browser'); assert.equal(states.at(-1).registered, true);
 const base=states.at(-1);assert.equal(base.kind,'details');
 const html=renderToStaticMarkup(createElement(DetailsView,{details:base.details,dismiss(){}}));
 assert.match(html,/allowed browser origins shown above and omit cookies/);
 assert.ok(html.includes(origin) && html.includes(draft.redirectUris) && html.includes('S256'));
 assert.doesNotMatch(html,/client_secret|Replace secret|Clone application/);
 assert.equal(await observe({...result,value:{...application,origins:['https://different.example']}},null,now,body),null);
 const different={status:200,value:{...application,displayName:'New',origins:['https://different.example']},etag:read.etag.replace('-1"','-2"')};
 assert.equal(await edited(different,base,{displayName:'New',redirectUris:application.redirectUris},now),null);
 owner.suspend();assert.equal(states.at(-1).outcome,'browser-created');
});

test('Given_a_public_device_When_registered_and_renamed_Then_only_its_identifier_and_display_name_are_used', async t => {
 const fields = { clientId: draft.clientId, displayName: draft.displayName };
 const deviceDraft = { ...draft, origins: 'https://portal.example' };
 assert.deepEqual(validateDevice(deviceDraft).input, fields);
 assert.ok(validateDevice({ ...deviceDraft, displayName: '' }).errors.displayName);
 assert.deepEqual(validateEdit(deviceDraft, 'managed-device-v1').input, { displayName: fields.displayName, redirectUris: [] });
 const application = { ...details, profile: 'managed-device-v1', credential: null, redirectUris: [] };
 const result = { status: 201, value: application, etag: read.etag };
 const { owner, states } = setup(t, { createDevice: async input => { assert.deepEqual(input, fields); return result; } });
 owner.newForm();
 await owner.create(deviceDraft, 'device'); assert.equal(states.at(-1).registered, true);
 const saved = states.at(-1);
 assert.equal(saved.kind, 'details');
 const html = renderToStaticMarkup(createElement(DetailsView, { details: saved.details, dismiss() {} }));
 assert.match(html, /urn:ietf:params:oauth:grant-type:device_code/);
 assert.match(html, /On slow_down, add five seconds to the interval/);
 assert.doesNotMatch(html, /S256|Replace secret|Clone application/);
 for (const change of [{ credential: details.credential }, { redirectUris: input.redirectUris }, { origins: [] }, { clientSecret: secret }, { profile: 'managed-native-v1' }]) {
   assert.equal(await observe({ ...result, value: { ...application, ...change } }, null, now, fields), null);
 }
 owner.suspend();
 assert.equal(states.at(-1).outcome, 'device-created');
});

test('Given_a_machine_registration_When_created_Then_the_service_receives_one_secret_and_no_callbacks', async t => {
 const service = { ...draft, redirectUris: '', clientId: 'indexer' };
 const body = validateMachine(service, now).input;
 assert.deepEqual(body, {clientId:service.clientId, displayName:draft.displayName, credentialExpiresAt:draft.credentialExpiresAt});
 for (const [key,value] of Object.entries({clientId:'bad id',displayName:'',credentialExpiresAt:'2000-01-01T00:00:00Z'}))
   assert.ok(validateMachine({...service,[key]:value}, now).errors[key]);
 assert.deepEqual(validateEdit(service,'managed-machine-v1').input.redirectUris, []);
 assert.ok(validateEdit(draft,'managed-machine-v1').errors.redirectUris);
 const application = {...details,clientId:service.clientId,profile:'managed-machine-v1',redirectUris:[]};
 const response = {...success,value:{application,clientSecret:secret}};
 const {owner,states} = setup(t,{createMachine:async input => {assert.deepEqual(input,body);return response;}});
 owner.newForm(); await owner.create(service,'machine');
 const base=states.at(-1); assert.equal(base.kind,'created'); assert.equal(base.secret,secret);
 const html=renderToStaticMarkup(createElement(DetailsView,{details:base.details,dismiss(){}}));
 assert.match(html,/client_credentials/); assert.match(html,/client_secret_basic/);
 const keyed = {...application,profile:'managed-machine-key-v1'};
 const keyedPage = renderToStaticMarkup(createElement(DetailsView,{details:keyed,dismiss(){}}));
 assert.match(html, /Managed machine client with a shared secret/);
 assert.match(keyedPage, /Managed machine client with a public key/);
 assert.match(keyedPage,/private_key_jwt/); assert.match(keyedPage,/RS256/); assert.match(keyedPage,/Retire application/);
 assert.doesNotMatch(keyedPage,/Replace secret|Edit application|client_secret_basic|client_secret&quot;/);
 assert.match(keyedPage,/Replace public key/);
 assert.match(keyedPage,/one API audience at a time/);
 assert.match(keyedPage,/fresh assertion identifier/);
 const publicFields = {kid:'orders-signing',modulus:Buffer.alloc(384,191).toString('base64url'),exponent:'AQAB'};
 const material = {kty:'RSA',kid:publicFields.kid,alg:'RS256',use:'sig',n:publicFields.modulus,e:'AQAB'};
 assert.deepEqual(validatePublicKey(publicFields).key,material);
 for (const invalid of [{kid:''},{modulus:'AQ'},{exponent:'='},{exponent:'AB'},{exponent:'AA'},{exponent:'A'}])
   assert.equal(validatePublicKey({...publicFields,...invalid}).key,undefined);
 const generated = {status:201,value:keyed,etag:success.etag};
 let sawRotation = false;
 const keys = setup(t,{createMachineKey:async (input,csrf) => {
   assert.deepEqual(input,{application:body,publicKey:material});assert.equal(csrf,proof.value.requestToken);return generated;
 },replaceKey:async (id,version,input,csrf) => {
   assert.equal(id,keyed.id);assert.equal(version,generated.etag);assert.equal(csrf,proof.value.requestToken);
   assert.deepEqual(input,{publicKey:{...material,kid:'replacement'},credentialExpiresAt:body.credentialExpiresAt,confirm:true});
   sawRotation=true;return {status:200,value:keyed,etag:version.replace('-1"','-2"')};
 }});
 keys.owner.newForm();
 assert.ok((await keys.owner.create(service,'keyed-machine')).modulus);
 await keys.owner.create({...service,...publicFields},'keyed-machine'); assert.equal(keys.states.at(-1).registered, true);
 assert.equal(keys.states.at(-1).kind,'details');assert.equal(keys.states.at(-1).secret,undefined);
 keys.owner.open('replace');
 assert.ok((await keys.owner.replace({credentialExpiresAt:body.credentialExpiresAt,confirmed:false})).confirmed);
 await keys.owner.replace({...publicFields,kid:'replacement',credentialExpiresAt:body.credentialExpiresAt,confirmed:true});
 assert.equal(sawRotation,true);assert.ok(keys.states.some(state => state.kind === 'working' && state.operation === 'replace-key'));assert.equal(keys.states.at(-1).kind,'updated');assert.equal(keys.states.at(-1).secret,undefined);
 keys.owner.suspend();
 assert.equal(keys.states.at(-1).outcome,'updated');
 const replacedKey = renderToStaticMarkup(createElement(ProblemView, {state:keys.states.at(-1)}));
 assert.match(replacedKey, /public key was replaced/);
 assert.doesNotMatch(replacedKey, /secret/i);
 const confirmed=setup(t,{createMachineKey:async()=>generated});
 confirmed.owner.newForm();
 await confirmed.owner.create({...service,...publicFields},'keyed-machine');
 confirmed.owner.suspend();
 assert.equal(confirmed.states.at(-1).outcome,'key-created');
 const completed=renderToStaticMarkup(createElement(ProblemView,{state:confirmed.states.at(-1)}));
 assert.match(completed,/created with a public key/);
 assert.doesNotMatch(completed,/secret|changes were saved|may have been created/i);
 const lost=setup(t,{createMachineKey:async()=>({status:503})});
 lost.owner.newForm();await lost.owner.create({...service,...publicFields},'keyed-machine');
 assert.equal(lost.states.at(-1).outcome,'key-unknown');
 const problem=renderToStaticMarkup(createElement(ProblemView,{state:lost.states.at(-1)}));
 assert.doesNotMatch(problem,/undisplayed secret/);



 assert.doesNotMatch(html,/HTTPS callbacks|Clone application|S256/);
 for (const changed of [{profile:'managed-web-v1'},{redirectUris:[draft.redirectUris]},{credential:null}])
   assert.equal(await created({...response,value:{application:{...application,...changed},clientSecret:secret}},body,now),null);
 owner.suspend(); assert.equal(JSON.stringify(states.at(-1)).includes(secret),false);
});

const webKeyFields = { kid: 'web-signing', modulus: Buffer.alloc(384, 193).toString('base64url'), exponent: 'AQAB' };
const keyedWeb = { ...details, profile: 'managed-web-key-v1' };
const keyedWebCreated = { status: 201, value: keyedWeb, etag: read.etag };

test('Given_a_keyed_web_client_When_registered_and_edited_Then_exact_callbacks_and_S256_settings_are_preserved', async t => {
  const confirmed = setup(t, { createWebKey: async () => keyedWebCreated });
  confirmed.owner.newForm();
  await confirmed.owner.create({ ...draft, ...webKeyFields }, 'keyed-web');
  confirmed.owner.suspend();
  assert.equal(confirmed.states.at(-1).outcome, 'key-created');
  const expired = renderToStaticMarkup(createElement(ProblemView, {
    state: { ...confirmed.states.at(-1), reason: 'display-expired' }
  }));
  assert.match(expired, /created with a public key/);
  assert.doesNotMatch(expired, /secret|changes were saved|may have been created/i);
  const redirects = ['https://client.example/after-edit'];
  const next = { ...keyedWeb, displayName: 'Revised', redirectUris: redirects };
  const { owner, states, calls } = setup(t, {
    createWebKey: async (body, csrf) => {
      assert.deepEqual(body, { application: input, publicKey: validatePublicKey(webKeyFields).key });
      assert.equal(csrf, proof.value.requestToken);
      return keyedWebCreated;
    },
    edit: async (id, version, changes, csrf) => {
      assert.equal(id, details.id);
      assert.equal(version, read.etag);
      assert.equal(csrf, proof.value.requestToken);
      assert.deepEqual(changes, { displayName: next.displayName, redirectUris: redirects });
      return { status: 200, value: next, etag: version.replace('-1"', '-2"') };
    }
  });
  owner.newForm();
  assert.ok((await owner.create({ ...draft, ...webKeyFields, redirectUris: '' }, 'keyed-web')).redirectUris);
  assert.ok((await owner.create(draft, 'keyed-web')).modulus);
  assert.equal(calls.token, 0);
  await owner.create({ ...draft, ...webKeyFields }, 'keyed-web'); assert.equal(states.at(-1).registered, true);
  const saved = states.at(-1);
  assert.equal(saved.kind, 'details');
  assert.equal(saved.secret, undefined);
  assert.deepEqual(saved.details, keyedWeb);
  assert.equal(calls.create, 0);
  const page = renderToStaticMarkup(createElement(DetailsView, { details: saved.details, dismiss() {} }));
  for (const label of ['Edit application', 'Replace public key', 'Retire application', 'private_key_jwt', 'RS256', 'S256', draft.redirectUris]) assert.ok(page.includes(label));
  assert.doesNotMatch(page, /client_secret|Replace secret|Clone application|client_credentials|shared client secret/);
  const edit = renderToStaticMarkup(createElement(UpdateForm, { details: saved.details, action: 'edit' }));
  assert.match(edit, /editor-redirectUris/);
  assert.doesNotMatch(edit, /editor-modulus|editor-kid|editor-credentialExpiresAt/);
  await owner.openClone();
  assert.equal(states.at(-1), saved);
  owner.open('edit');
  await owner.edit({ displayName: next.displayName, redirectUris: redirects[0] });
  assert.equal(states.at(-1).kind, 'updated');
  assert.deepEqual(states.at(-1).details.redirectUris, redirects);
  for (const change of [{ profile: 'managed-web-v1' }, { profile: 'managed-machine-key-v1' }, { redirectUris: [] }, { clientSecret: secret }]) {
    assert.equal(await observe({ ...keyedWebCreated, value: { ...keyedWeb, ...change } }, null, now, input, true), null);
  }
});

test('Given_keyed_web_rotation_When_the_version_or_callbacks_change_Then_only_the_confirmed_successor_is_displayed', async t => {
  const expiry = '2031-01-01T00:00:00Z';
  const rotated = { ...keyedWeb, credential: { ...keyedWeb.credential, expiresAt: expiry } };
  const result = { status: 200, value: rotated, etag: read.etag.replace('-1"', '-2"') };
  const { owner, states } = setup(t, {
    details: async () => ({ ...read, value: keyedWeb }),
    replaceKey: async (id, version, body, csrf) => {
      assert.equal(id, keyedWeb.id);
      assert.equal(version, read.etag);
      assert.equal(csrf, proof.value.requestToken);
      assert.deepEqual(body, { publicKey: validatePublicKey(webKeyFields).key, confirm: true, credentialExpiresAt: expiry });
      return result;
    }
  });
  await owner.details(keyedWeb.id);
  const original = states.at(-1);
  owner.open('replace');
  const form = renderToStaticMarkup(createElement(UpdateForm, { details: keyedWeb, action: 'replace' }));
  assert.match(form, /Key expiry \(UTC\)/);
  assert.match(form, /Keep the private key on the application server/);
  assert.match(form, /aria-describedby="replacement-help"/);
  assert.doesNotMatch(form, /checked=""|secret/i);
  assert.match(form, /editor-confirmed/);
  assert.doesNotMatch(form, /editor-redirectUris|Replace secret/);
  assert.ok((await owner.replace({ ...webKeyFields, credentialExpiresAt: expiry, confirmed: false })).confirmed);
  await owner.replace({ ...webKeyFields, credentialExpiresAt: expiry, confirmed: true });
  assert.equal(states.at(-1).kind, 'updated');
  assert.equal(states.at(-1).secret, undefined);
  assert.deepEqual(states.at(-1).details, rotated);
  assert.equal(states.at(-1).keyReplaced, true);
  const pending = { ...webKeyFields, credentialExpiresAt: expiry, confirmed: true };
  const invalid = validateReplacement({ ...pending, confirmed: false }, now, true);
  assert.match(invalid.errors.confirmed, /current key/);
  assert.equal(invalid.input, undefined);
  for (const phase of ['denied', 'stale', 'lost']) {
    let attempts = 0;
    const recovery = setup(t, {
      details: async () => ({ ...read, value: keyedWeb }),
      token: async () => phase === 'denied' ? { status: 403 } : proof,
      replaceKey: async () => {
        attempts++;
        if (phase === 'lost') throw new Error(secret);
        return { status: 412 };
      }
    });
    await recovery.owner.details(keyedWeb.id);
    recovery.owner.open('replace');
    await recovery.owner.replace(pending);
    const failure = recovery.states.at(-1);
    assert.equal(failure.outcome, phase === 'denied' ? 'not-sent' : 'key-unknown');
    const help = renderToStaticMarkup(createElement(ProblemView, {state:failure, reload() {}}));
    assert.match(help, /Reload current details/);
    assert.match(help, phase === 'denied' ? /recent MFA/ : /public key may have changed/);
    assert.doesNotMatch(help, /secret|Retry/i);
    for (const value of [secret, pending.modulus]) assert.ok(!help.includes(value));
    await recovery.owner.replace(pending);
    await recovery.owner.details(keyedWeb.id);
    assert.equal(attempts, phase === 'denied' ? 0 : 1);
  }
  assert.ok(states.some(state => state.kind === 'working' && state.operation === 'replace-key'));
  for (const drift of [
    { ...result, etag: original.etag },
    { ...result, value: { ...rotated, redirectUris: ['https://client.example/different'] } },
    { ...result, value: { ...rotated, profile: 'managed-web-v1' } },
    { ...result, value: { ...rotated, clientSecret: secret } }
  ]) assert.equal(await keyReplaced(drift, original, expiry, now), null);
});

test('Given_each_registration_profile_When_interrupted_Then_recovery_matches_the_dispatch_boundary', async t => {
  const service = { ...details, redirectUris: [], profile: 'managed-machine-v1' };
  const native = { ...details, credential: null, profile: 'managed-native-v1' };
  const origins = ['https://portal.example'];
  const profiles = [
    ['web', 'create', details, 'unknown', 'created'],
    ['par-web', 'create', { ...details, requirePar: true }, 'unknown', 'created'],
    ['machine', 'createMachine', service, 'unknown', 'created'],
    ['keyed-machine', 'createMachineKey', { ...service, profile: 'managed-machine-key-v1' }, 'key-unknown', 'key-created'],
    ['keyed-web', 'createWebKey', keyedWeb, 'key-unknown', 'key-created'],
    ['native', 'createNative', native, 'native-unknown', 'native-created'],
    ['browser', 'createBrowser', { ...native, profile: 'managed-browser-v1', origins }, 'browser-unknown', 'browser-created'],
    ['device', 'createDevice', { ...native, profile: 'managed-device-v1', redirectUris: [] }, 'device-unknown', 'device-created']
  ];
  for (const [profile, method, application, uncertain, confirmed] of profiles) {
    const disclosed = confirmed === 'created';
    const value = disclosed ? { application, clientSecret: secret } : application;
    const fields = { ...draft, ...(profile.startsWith('keyed-') ? webKeyFields : {}),
      redirectUris: application.redirectUris.join('\n'), origins: application.origins?.join('\n') };
    for (const phase of ['proof', 'pending', 'lost', 'confirmed']) {
      const delayed = deferred();
      let sends = 0;
      const { owner, states } = setup(t, {
        token: () => phase === 'proof' ? delayed.promise : Promise.resolve(proof),
        [method]: () => { sends++; return delayed.promise; }
      });
      owner.newForm();
      const work = owner.create(fields, profile);
      await Promise.resolve();
      assert.equal(sends, phase === 'proof' ? 0 : 1, profile);
      const interrupted = phase === 'pending' || phase === 'proof';
      if (interrupted) owner.suspend();
      const count = states.length;
      if (phase === 'lost') delayed.reject(new Error(secret));
      else delayed.resolve(phase === 'proof' ? proof : { status: 201, value, etag: read.etag });
      await work;
      if (interrupted) assert.equal(states.length, count);
      if (phase === 'confirmed') {
        assert.equal(states.at(-1).kind, disclosed ? 'created' : 'details', profile);
        owner.suspend();
      }
      const result = states.at(-1);
      assert.equal(result.kind, 'problem');
      assert.equal(result.outcome, phase === 'proof' ? 'not-sent' : phase === 'confirmed' ? confirmed : uncertain, profile);
      const html = renderToStaticMarkup(createElement(ProblemView, { state: result }));
      assert.equal(html.includes('may have been created'), phase === 'lost' || phase === 'pending');
      assert.equal(html.includes('undisplayed secret'), disclosed && (phase === 'lost' || phase === 'pending'));
      assert.equal(html.includes(secret) || JSON.stringify(result).includes(secret), false);
      assert.equal(sends, phase === 'proof' ? 0 : 1);
    }
  }
});
