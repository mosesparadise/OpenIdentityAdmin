import fs from 'node:fs';
import assert from 'node:assert/strict';
import test from 'node:test';
import { inventory, securityCompatibility, ContractViolation } from '../tooling/contracts.mjs';
import { validate } from '../tooling/validate.mjs';
import { requireBaselineInventory } from '../tooling/baseline.mjs';
import { compatibility, requireCleanDiff } from '../tooling/compatibility.mjs';

const fixture = JSON.parse(fs.readFileSync(new URL('./generated/bff-v1.fixture.json', import.meta.url)));
const list = '/bff/api/v1/examples', item = list + '/{id}';
const changed = mutate => { const candidate = structuredClone(fixture); mutate(candidate); return candidate; };

test('nonempty native fixture inventory is exact', () => assert.equal(inventory(fixture, 'bff').size, 3));
test('unchanged baseline passes the real diff process', () => assert.equal(compatibility(fixture, fixture, 'bff'), true));
test('additive optional request field passes', () => assert.equal(compatibility(fixture, changed(d => {
  d.components.schemas.ExampleUpdate.properties.note = { type: 'string' };
}), 'bff'), true));

const mutations = {
  'removed operation': d => delete d.paths[item].put,
  'duplicate operation ID': d => { d.paths[item].put.operationId = 'ListExamples'; },
  'missing operation ID': d => delete d.paths[item].put.operationId,
  'security removed': d => delete d.paths[item].put.security,
  'anonymous security alternative': d => { d.paths[item].put.security.push({}); },
  'explicit anonymous security': d => { d.paths[item].put.security = []; },
  'permission weakened': d => { d.paths[item].put['x-required-permission'] = 'examples.read'; },
  'downstream major silently changed': d => { d.paths[item].put['x-downstream-api-version'] = 2; },
  'browser bearer credential added': d => { d.components.securitySchemes.Bearer = { type: 'http', scheme: 'bearer' }; },
  'new POST lacks antiforgery proof': d => { d.paths[list].post = structuredClone(d.paths[item].put); d.paths[list].post.operationId = 'CreateExample'; d.paths[list].post.parameters = []; },
  'antiforgery precondition removed': d => { d.paths[item].put.parameters = d.paths[item].put.parameters.filter(p => p.name !== 'X-CSRF-TOKEN'); },
  'concurrency precondition optional': d => { d.paths[item].put.parameters.find(p => p.name === 'If-Match').required = false; },
  'etag response header removed': d => delete d.paths[item].get.responses['200'].headers.ETag,
  'required response field removed': d => { delete d.components.schemas.Example.properties.id; d.components.schemas.Example.required = d.components.schemas.Example.required.filter(n => n !== 'id'); },
  'new required request field': d => { d.components.schemas.ExampleUpdate.properties.note = { type: 'string' }; d.components.schemas.ExampleUpdate.required.push('note'); },
  'request type changed': d => { d.components.schemas.ExampleUpdate.properties.label.type = 'integer'; },
  'request bound tightened': d => { d.components.schemas.ExampleUpdate.properties.label.maxLength = 40; },
  'nullable output expansion': d => { d.components.schemas.Example.properties.id.type = ['string', 'null']; },
  'response enum expansion': d => { d.components.schemas.ExampleState.enum.push('Unknown'); },
  'external ref': d => { d.components.schemas.External = { $ref: 'https://example.invalid/schema' }; },
  'dynamic ref unsupported': d => { d.components.schemas.External = { $dynamicRef: '#meta' }; },
  'pathItems unsupported': d => { d.components.pathItems = {}; },
  'wrong browser path': d => { d.paths['/api/v1/leak'] = d.paths[list]; }
};
for (const [name, mutate] of Object.entries(mutations)) {
  test(`rejects ${name}`, () => assert.throws(() => compatibility(fixture, changed(mutate), 'bff'), ContractViolation));
}
test('empty fixture cannot substitute for exercised operations', () => assert.throws(() => inventory({ ...fixture, paths: {} }, 'bff')));

test('empty BFF inventory still rejects bearer security definitions', () => {
  const empty = { ...fixture, paths: {}, components: { securitySchemes: { Bearer: { type: 'http', scheme: 'bearer' } } } };
  assert.throws(() => inventory(empty, 'bff', true));
});
test('native schema validator accepts all representative semantics', async () => await validate(fixture, 'bff'));
test('native schema validator rejects unresolved local reference', async () => {
  await assert.rejects(validate(changed(d => { d.components.schemas.ExampleUpdate.properties.label = { $ref: '#/components/schemas/Missing' }; }), 'bff'));
});
test('native schema validator rejects malformed response', async () => {
  await assert.rejects(validate(changed(d => { d.paths[item].put.responses['200'] = { invalid: true }; }), 'bff'));
});
test('diff evidence rejects malformed output and unsuccessful processes', () => {
  requireCleanDiff({ status: 0, stdout: '[]' });
  for (const result of [{ status: 1, stdout: '[]' }, { status: 2, stdout: '[]' }, { status: null, stdout: '[]' },
    { status: 0, stdout: '[]', error: new Error('timeout') }, ...['', 'null', '""', '{"length":0}', '[{}]'].map(stdout => ({ status: 0, stdout }))]) {
    assert.throws(() => requireCleanDiff(result), error => !(error instanceof ContractViolation));
  }
  for (const [status, level] of [[0, 2], [0, 3], [1, 1]]) {
    assert.throws(() => requireCleanDiff({ status, stdout: JSON.stringify([{ id: 'changed', level, text: 'changed' }]) }), error => !(error instanceof ContractViolation));
  }
  for (const [status, level] of [[0, 1], [1, 2], [1, 3]]) {
    assert.throws(() => requireCleanDiff({ status, stdout: JSON.stringify([{ id: 'changed', level, text: 'changed' }]) }), ContractViolation);
  }
});
test('baseline inventory rejects omission except the exact initial commit', () => {
  const base = '0c1de1e8b5dbee5f53d0efff7814fdc03dfd6e93', future = '1'.repeat(40);
  const files = new Set(['generated/v1.json', 'generated/bff-v1.json', 'tests/generated/v1.fixture.json', 'tests/generated/bff-v1.fixture.json'].map(p => 'src/frontend/IdentityPlatform.Admin.Contracts/' + p));
  assert.equal(requireBaselineInventory(base, new Set()), false);
  assert.equal(requireBaselineInventory(future, files), true);
  assert.throws(() => requireBaselineInventory(future, new Set()));
  assert.throws(() => requireBaselineInventory('main', files));
  for (const file of files) {
    const incomplete = new Set(files); incomplete.delete(file);
    assert.throws(() => requireBaselineInventory(base, incomplete));
    assert.throws(() => requireBaselineInventory(future, incomplete));
  }
});
test('unsupported referenced or path-level preconditions fail closed even unchanged', () => {
  const referenced = changed(d => {
    d.components.schemas.EditVersion = { type: 'string', minLength: 1 };
    d.paths[item].put.parameters.find(p => p.name === 'If-Match').schema = { $ref: '#/components/schemas/EditVersion' };
  });
  assert.throws(() => compatibility(referenced, referenced, 'bff'), ContractViolation);
  const relaxed = structuredClone(referenced); relaxed.components.schemas.EditVersion.minLength = 0;
  assert.throws(() => compatibility(referenced, relaxed, 'bff'), ContractViolation);
  for (const mutate of [
    d => { d.paths[item].parameters = [{ in: 'header', name: 'If-Match', required: true, schema: { type: 'string' } }]; },
    d => { d.paths[item].get.responses['200'].headers.ETag = { $ref: '#/components/headers/EditVersion' }; },
    d => { d.paths[item].get.responses['200'] = { $ref: '#/components/responses/Example' }; }
  ]) {
    const unsupported = changed(mutate);
    assert.throws(() => compatibility(unsupported, unsupported, 'bff'), ContractViolation);
  }
});

const browserStatus = JSON.parse(fs.readFileSync(new URL('../generated/bff-v1.browser.json', import.meta.url)));
const statusChanged = mutate => { const candidate = structuredClone(browserStatus); mutate(candidate.paths['/bff/session'].get, candidate); return candidate; };
test('Given dormant browser status When inventoried Then only the explicit public local read is admitted', () => {
  assert.equal(inventory(browserStatus, 'bff').size, 87);
  assert.deepEqual(Object.keys(browserStatus.paths).sort(), ['/bff/api/v1/applications', '/bff/api/v1/applications/antiforgery', '/bff/api/v1/applications/browser-registrations', '/bff/api/v1/applications/device-registrations', '/bff/api/v1/applications/machine-registrations', '/bff/api/v1/applications/machine-key-registrations', '/bff/api/v1/applications/web-key-registrations', '/bff/api/v1/applications/{id}/key-replacements', '/bff/api/v1/applications/native-registrations', '/bff/api/v1/applications/{id}', '/bff/api/v1/applications/{id}/clone', '/bff/api/v1/applications/{id}/access-policy', '/bff/api/v1/applications/{id}/consent-policy', '/bff/api/v1/applications/{id}/disable', '/bff/api/v1/applications/{id}/enable', '/bff/api/v1/applications/{id}/grant-revocations', '/bff/api/v1/applications/{id}/grant-revocations/{jobId}', '/bff/api/v1/applications/{id}/grant-revocations/{jobId}/continue', '/bff/api/v1/applications/{id}/retirement', '/bff/api/v1/applications/{id}/scopes', '/bff/api/v1/applications/{id}/secret-replacements', '/bff/api/v1/audiences', '/bff/api/v1/audiences/antiforgery', '/bff/api/v1/audiences/deletions/{jobId}', '/bff/api/v1/audiences/{id}', '/bff/api/v1/retired-applications', '/bff/api/v1/roles', '/bff/api/v1/roles/antiforgery/token', '/bff/api/v1/roles/permissions/antiforgery/token', '/bff/api/v1/roles/{id}/permissions', '/bff/api/v1/scopes', '/bff/api/v1/scopes/antiforgery', '/bff/api/v1/scopes/deletions/{jobId}', '/bff/api/v1/scopes/{id}', '/bff/api/v1/users', '/bff/api/v1/users/{id}', '/bff/api/v1/users/{id}/deletion', '/bff/api/v1/users/{id}/deletion-job', '/bff/api/v1/users/{id}/deletion-job/resume', '/bff/api/v1/users/deletion/antiforgery/token', '/bff/api/v1/users/{id}/claims', '/bff/api/v1/users/claims/antiforgery/token', '/bff/api/v1/users/{id}/roles', '/bff/api/v1/users/{id}/roles/removals', '/bff/api/v1/users/{id}/disable', '/bff/api/v1/users/disable/antiforgery/token', '/bff/api/v1/users/{id}/unlock', '/bff/api/v1/users/{id}/recovery-requests', '/bff/api/v1/users/recovery-requests/antiforgery/token', '/bff/api/v1/users/unlock/antiforgery/token', '/bff/api/v1/users/antiforgery/token', '/bff/api/v1/key-inventory', '/bff/api/v1/configuration-health', '/bff/api/v1/configuration-health/{id}/evaluations', '/bff/api/v1/audit-events', '/bff/api/v1/authorizations', '/bff/api/v1/authorizations/{id}/revoke', '/bff/api/v1/authorizations/antiforgery/token', '/bff/api/v1/tokens', '/bff/api/v1/sessions', '/bff/api/v1/subject-revocations', '/bff/session'].sort());
  const registration = browserStatus.components.schemas.ApplicationCreate;
  assert.equal(registration.properties.requirePar.type, 'boolean');
  assert.ok(!registration.required.includes('requirePar'));
  for (const schema of [registration, browserStatus.components.schemas.ApplicationDetails]) {
    assert.equal(schema.properties.postLogoutRedirectUri.maxLength, 2048);
    assert.ok(!schema.required.includes('postLogoutRedirectUri'));
  }
  const subject = browserStatus.paths['/bff/api/v1/subject-revocations'];
  assert.equal(subject.get['x-required-permission'], 'grants.read');
  assert.deepEqual(subject.post['x-required-permissions'], ['grants.revoke', 'grants.read']);
  assert.equal(subject.post['x-required-permission'], 'grants.revoke');
  assert.equal(subject.post['x-persisted-mfa-max-age-exclusive-seconds'], 300);
  for (const name of ['Idempotency-Key', 'X-CSRF-TOKEN']) {
    assert.equal(subject.post.parameters.find(field => field.name === name).required, true);
  }
  assert.deepEqual(browserStatus.components.schemas.SubjectProgress.properties.state.enum, ['queued', 'processing', 'stopped', 'succeeded']);
  const issuerKeys = browserStatus.paths['/bff/api/v1/key-inventory'];
  assert.deepEqual(Object.keys(issuerKeys), ['get']);
  assert.equal(issuerKeys.get['x-required-permission'], 'keys.read');
  assert.equal(issuerKeys.get['x-downstream-api-version'], 1);
  const { InventoryReport, InventoryEntry, CertificateInfo } = browserStatus.components.schemas;
  assert.equal(InventoryReport.properties.items.minItems, 3);
  assert.equal(InventoryReport.properties.items.maxItems, 17);
  assert.equal(InventoryReport.properties.capturedAt.type, 'integer');
  assert.deepEqual(InventoryEntry.properties.validity.enum, ['NotYetValid', 'Valid', 'Expiring', 'Expired']);
  assert.deepEqual(CertificateInfo.properties.purpose.enum, ['Signing', 'Encryption', 'Wrapping']);
  assert.deepEqual(CertificateInfo.properties.role.enum, ['Active', 'Staged', 'Retiring']);
  assert.deepEqual(Object.keys(CertificateInfo.properties).sort(),
    ['certificateSha256', 'keySha256', 'notAfter', 'notBefore', 'purpose', 'role']);
  assert.equal(CertificateInfo.properties.keySha256.pattern, '^[0-9A-F]{64}$');
  assert.equal(CertificateInfo.properties.notAfter.type, 'integer');
  const dashboard = browserStatus.paths['/bff/api/v1/configuration-health'].get;
  assert.equal(dashboard['x-required-permission'], 'configuration.read');
  assert.deepEqual(dashboard.parameters.map(field => field.name), ['application', 'state', 'rule', 'cursor']);
  assert.equal(dashboard.parameters[2].schema.enum.length, 5);
  const evaluate = browserStatus.paths['/bff/api/v1/configuration-health/{id}/evaluations'].post;
  assert.deepEqual(evaluate['x-required-permissions'], ['configuration.evaluate', 'configuration.read']);
  assert.equal(evaluate['x-persisted-mfa-max-age-exclusive-seconds'], 300);
  assert.ok(evaluate.parameters.find(field => field.name === 'X-CSRF-TOKEN').required);
  const tag = evaluate.parameters.find(field => field.name === 'If-Match');
  assert.ok(tag.required);
  assert.match('"12345678-1234-1234-1234-123456789012.00000000-0000-0000-0000-000000000000"', new RegExp(tag.schema.pattern));
  assert.deepEqual(browserStatus.components.schemas.EvaluationConfirmation.properties.confirmed.enum, [true]);
  assert.equal(browserStatus.components.schemas.DashboardItem.additionalProperties, false);
  const issue = browserStatus.components.schemas.DashboardIssue.properties;
  assert.equal(issue.firstSeenAt.type, "integer");
  assert.deepEqual(issue.resolvedAt.type, ["null", "integer"]);
  assert.equal(issue.reason.enum.length, 6);
  assert.ok(issue.reason.enum.includes("InvalidTokenLifetime"));
  const audit = browserStatus.paths['/bff/api/v1/audit-events'].get;
  assert.equal(audit['x-required-permission'], 'audit.read');
  assert.deepEqual(audit.parameters.map(parameter => parameter.name), ['actor', 'target', 'action', 'outcome', 'from', 'until', 'cursor', 'pageSize', 'journal']);
  assert.deepEqual(audit.parameters.at(-1).schema.enum, ['browser', 'ticket']);
  assert.ok(audit.parameters[2].schema.enum.includes('BrowserLoginDenied'));
  assert.ok(audit.parameters[2].schema.enum.includes('TicketRevoked'));
  assert.ok(audit.parameters[3].schema.enum.includes('Committed'));
  assert.equal(browserStatus.components.schemas.AuditEntry.additionalProperties, false);
  assert.ok(audit.parameters.find(parameter => parameter.name === 'action').schema.enum.includes('ApplicationCreated'));
  const access = browserStatus.paths['/bff/api/v1/authorizations/{id}/revoke'].post;
  assert.equal(access['x-required-permission'], 'grants.revoke');
  assert.equal(access['x-persisted-mfa-max-age-exclusive-seconds'], 300);
  assert.equal(access.parameters.find(parameter => parameter.name === 'X-CSRF-TOKEN').required, true);
  const withdrawal = browserStatus.components.schemas.RevokeAccess.properties;
  assert.deepEqual(withdrawal.reason.enum, ['account-request', 'security-review']);
  assert.deepEqual(withdrawal.confirmed.enum, [true]);
  assert.equal(browserStatus.paths['/bff/api/v1/authorizations'].get['x-required-permission'], 'grants.read');
  assert.equal(browserStatus.paths['/bff/api/v1/tokens'].get['x-required-permission'], 'grants.read');
  assert.equal(browserStatus.paths['/bff/api/v1/sessions'].get['x-required-permission'], 'sessions.read');
  const membership = browserStatus.paths['/bff/api/v1/users/{id}/roles'];
  assert.equal(membership.get['x-required-permission'], 'users.write');
  assert.equal(membership.post['x-persisted-mfa-max-age-exclusive-seconds'], 300);
  assert.deepEqual(membership.post.parameters.map(p => p.name).sort(), ['If-Match', 'X-CSRF-TOKEN', 'id']);
  for (const path of ['/bff/api/v1/users/{id}/roles', '/bff/api/v1/users/{id}/roles/removals']) {
    const document = structuredClone(browserStatus), operation = document.paths[path].post;
    assert.equal(operation['x-persisted-mfa-max-age-exclusive-seconds'], 300);
    assert.equal(operation['x-required-permission'], 'users.write');
    operation.parameters = operation.parameters.filter(p => p.name !== 'If-Match');
    assert.throws(() => inventory(document, 'bff'), /precondition/);
  }
  const permissions = browserStatus.paths['/bff/api/v1/roles/{id}/permissions'];
  assert.deepEqual(permissions.put['x-required-permissions'], ['roles.permissions', 'administrators.assign']);
  assert.equal(permissions.put['x-persisted-mfa-max-age-exclusive-seconds'], undefined);
  for (const mutation of [
    doc => { delete doc.paths['/bff/api/v1/roles/{id}/permissions'].put['x-required-permissions']; },
    doc => { doc.paths['/bff/api/v1/roles/{id}/permissions'].put['x-persisted-mfa-max-age-exclusive-seconds'] = 300; },
    doc => { delete doc.paths['/bff/api/v1/roles/permissions/antiforgery/token'].get['x-required-permissions']; },
    doc => { delete doc.paths['/bff/api/v1/roles/{id}/permissions'].put.responses['202']; }
  ]) {
    const changed = structuredClone(browserStatus);
    mutation(changed);
    assert.throws(() => inventory(changed, 'bff'), ContractViolation);
  }
  const roles = browserStatus.paths['/bff/api/v1/roles'];
  assert.deepEqual(Object.keys(roles).sort(), ['get', 'post']);
  assert.equal(roles.post['x-required-permission'], 'roles.write');
  assert.equal(roles.post['x-persisted-mfa-max-age-exclusive-seconds'], 300);
  assert.equal(browserStatus.paths['/bff/api/v1/roles/antiforgery/token'].get['x-downstream-api-version'], undefined);
  assert.equal(roles.get['x-required-permission'], 'roles.read');
  const users = browserStatus.paths['/bff/api/v1/users'];
  const profile = browserStatus.paths['/bff/api/v1/users/{id}'];
  const proof = browserStatus.paths['/bff/api/v1/users/antiforgery/token'].get;
  assert.equal(users.get['x-required-permission'], 'users.read');
  for (const operation of [users.post, profile.get, profile.put, proof]) assert.equal(operation['x-required-permission'], 'users.write');
  for (const operation of [users.post, profile.put]) assert.equal(operation['x-persisted-mfa-max-age-exclusive-seconds'], 300);
  assert.equal(profile.get['x-persisted-mfa-max-age-exclusive-seconds'], undefined);
  assert.deepEqual(Object.keys(profile.put.responses).sort(), ['200', '400', '401', '403', '404', '409', '412', '428', '503']);
  assert.deepEqual(Object.keys(users.post.responses).sort(), ['201', '400', '401', '403', '409', '503']);
  assert.deepEqual(Object.keys(profile.get.responses).sort(), ['200', '400', '401', '403', '404', '409', '503']);
  assert.equal(profile.put.parameters.find(parameter => parameter.name === 'If-Match').required, true);
  assert.equal(profile.put.parameters.find(parameter => parameter.name === 'X-CSRF-TOKEN').required, true);
  assert.equal(proof['x-downstream-api-version'], undefined);
  const clone = browserStatus.paths['/bff/api/v1/applications/{id}/clone'].post;
  assert.equal(clone.operationId, 'CloneBrowserApplication');
  assert.equal(clone['x-required-permission'], 'applications.write');
  assert.equal(clone['x-persisted-mfa-max-age-exclusive-seconds'], 300);
  assert.deepEqual(clone.security, [{ BrowserSession: [] }]);
  for (const header of ['If-Match', 'X-CSRF-TOKEN']) {
    assert.equal(clone.parameters.find(parameter => parameter.in === 'header' && parameter.name === header).required, true);
  }
  assert.equal(clone.responses['201'].headers.ETag.required, true);
  const unboundClone = structuredClone(browserStatus);
  unboundClone.paths['/bff/api/v1/applications/{id}/clone'].post.parameters = clone.parameters.filter(parameter => parameter.name !== 'If-Match');
  assert.throws(() => inventory(unboundClone, 'bff'), ContractViolation);

  for (const mutate of [op => { op.security = [{}]; }, op => { delete op['x-required-permission']; },
    op => { op.parameters.find(parameter => parameter.name === 'If-Match').required = false; },
    op => { op.parameters.find(parameter => parameter.name === 'X-CSRF-TOKEN').required = false; }]) {
    const candidate = structuredClone(browserStatus);
    mutate(candidate.paths['/bff/api/v1/applications/{id}/clone'].post);
    assert.throws(() => compatibility(browserStatus, candidate, 'bff'), ContractViolation);
  }
  const management = browserStatus.paths['/bff/api/v1/applications'].get;
  assert.deepEqual(management.security, [{ BrowserSession: [] }]);
  assert.equal(management['x-required-permission'], 'applications.read');
  assert.deepEqual(browserStatus.paths['/bff/session'].get.security, [{}, { BrowserSession: [] }]);
  assert.throws(() => inventory(statusChanged((op, doc) => { doc.paths['/bff/api/v1/applications'].get.security = [{}]; }), 'bff'));
  assert.throws(() => inventory(browserStatus, 'api'));
});
test('Given browser status When authentication or cache semantics drift Then validation rejects the contract', () => {
  for (const mutate of [op => { op.security = []; }, op => { delete op['x-browser-session-status']; },
    op => { op.responses['200'].headers['Cache-Control'].schema.const = 'public'; },
    op => { delete op.responses['503']; }, op => { op['x-downstream-api-version'] = 1; }]) {
    assert.throws(() => inventory(statusChanged(mutate), 'bff'));
  }
});
test('Given browser status When a native route or extra verb is substituted Then no broad exception admits it', () => {
  assert.throws(() => inventory(statusChanged((op, doc) => { doc.paths['/bff/login/resume'] = doc.paths['/bff/session']; delete doc.paths['/bff/session']; }), 'bff'));
  assert.throws(() => inventory(statusChanged((op, doc) => { doc.paths['/bff/session'].post = structuredClone(op); }), 'bff'));
});

test('Given application token acquisition When identity cache or method changes Then the exact local boundary fails closed', () => {
  for (const change of [op => { op.security = [{}]; }, op => { delete op.responses['401']; },
    op => { op.responses['200'].headers['Cache-Control'].schema.const = 'public'; },
    op => { op['x-downstream-api-version'] = 1; }, op => { op.operationId = 'GenericToken'; }]) {
    const candidate = structuredClone(browserStatus);
    change(candidate.paths['/bff/api/v1/applications/antiforgery'].get);
    assert.throws(() => inventory(candidate, 'bff'));
  }
  const pathInput = structuredClone(browserStatus);
  pathInput.paths['/bff/api/v1/applications/antiforgery'].parameters = [{ in: 'query', name: 'unexpected', required: false, schema: { type: 'string' } }];
  assert.throws(() => inventory(pathInput, 'bff'));
  const candidate = structuredClone(browserStatus);
  candidate.paths['/bff/api/v1/applications/antiforgery'].post = structuredClone(candidate.paths['/bff/api/v1/applications/antiforgery'].get);
  delete candidate.paths['/bff/api/v1/applications/antiforgery'].get;
  assert.throws(() => inventory(candidate, 'bff'));
});


test('Given real application updates When native contracts are generated Then independent authority and finite update shapes remain explicit', () => {
  const path = '/bff/api/v1/applications/{id}';
  const edit = browserStatus.paths[path].put;
  const replace = browserStatus.paths[path + '/secret-replacements'].post;
  assert.equal(edit.operationId, 'EditBrowserApplication');
  assert.equal(replace.operationId, 'ReplaceBrowserApplicationSecret');
  assert.equal(edit['x-required-permission'], 'applications.write');
  assert.equal(replace['x-required-permission'], 'applications.credentials');
  assert.equal(replace['x-persisted-mfa-max-age-exclusive-seconds'], 300);
  assert.equal(edit.responses['200'].content['application/json'].schema.$ref, '#/components/schemas/ApplicationDetails');
  assert.equal(replace.responses['200'].content['application/json'].schema.$ref, '#/components/schemas/ApplicationCredentialOutput');
  const lifecycle = ['/disable', '/enable'].map(suffix => browserStatus.paths[path + suffix].post);
  for (const operation of lifecycle) {
    assert.equal(operation['x-required-permission'], 'applications.disable');
    assert.equal(operation['x-persisted-mfa-max-age-exclusive-seconds'], 300);
    assert.equal(operation.responses['200'].content['application/json'].schema.$ref, '#/components/schemas/ApplicationDetails');
  }
  const input = browserStatus.components.schemas.ApplicationLifecycle;
  assert.deepEqual(input.properties.reason.enum, ['maintenance', 'security', 'configuration']);
  assert.deepEqual(input.properties.confirm.enum, [true]);
  assert.deepEqual(input.required.slice().sort(), ['confirm', 'reason']);
  for (const operation of [edit, replace, ...lifecycle]) {
    assert.deepEqual(Object.keys(operation.responses).sort(), ['200', '400', '401', '403', '404', '409', '412', '428', '503']);
    assert.deepEqual(operation.security, [{ BrowserSession: [] }]);
    assert.equal(operation.responses['200'].headers.ETag.required, true);
    for (const name of ['If-Match', 'X-CSRF-TOKEN']) assert.equal(operation.parameters.find(p => p.name === name).required, true);
  }
  assert.deepEqual(Object.keys(browserStatus.components.schemas.ApplicationEdit.properties).sort(), ['displayName', 'redirectUris']);
  assert.deepEqual(Object.keys(browserStatus.components.schemas.ApplicationSecretReplacement.properties).sort(), ['confirmed', 'credentialExpiresAt']);
});


test('Given application replacement When MFA or strong version semantics weaken Then compatibility fails closed', () => {
  const path = '/bff/api/v1/applications/{id}/secret-replacements';
  for (const mutate of [op => { delete op['x-persisted-mfa-max-age-exclusive-seconds']; },
    op => { op['x-persisted-mfa-max-age-exclusive-seconds'] = 301; },
    op => { op.parameters = op.parameters.filter(p => p.name !== 'If-Match'); }]) {
    const changed = structuredClone(browserStatus);
    mutate(changed.paths[path].post);
    assert.throws(() => securityCompatibility(browserStatus, changed, 'bff'), ContractViolation);
  }
  const missing = structuredClone(browserStatus);
  missing.paths[path].post.parameters = missing.paths[path].post.parameters.filter(p => p.name !== 'If-Match');
  assert.throws(() => inventory(missing, 'bff'), ContractViolation);
});

for (const resource of ['scopes', 'audiences']) test(`Given ${resource} token acquisition When local authority shape changes Then the narrow exception rejects it`, () => {
  const path = `/bff/api/v1/${resource}/antiforgery`;
  for (const change of [op => { op.security = [{}]; }, op => { delete op.responses['401']; },
    op => { op.responses['200'].headers['Cache-Control'].schema.const = 'public'; },
    op => { op['x-downstream-api-version'] = 1; }, op => { op.operationId = 'GenericToken'; },
    op => { op['x-required-permission'] = 'scopes.read'; }, op => { op.requestBody = { required: true }; }]) {
    const candidate = structuredClone(browserStatus); change(candidate.paths[path].get);
    assert.throws(() => inventory(candidate, 'bff'));
  }
  const moved = structuredClone(browserStatus); moved.paths[path + '/alias'] = moved.paths[path]; delete moved.paths[path];
  assert.throws(() => inventory(moved, 'bff'));
  const verb = structuredClone(browserStatus); verb.paths[path].post = verb.paths[path].get; delete verb.paths[path].get;
  assert.throws(() => inventory(verb, 'bff'));
});


test('Given permanent retirement When dual authority or replay bindings drift Then compatibility rejects the change', () => {
  const path = '/bff/api/v1/applications/{id}/retirement';
  const operation = browserStatus.paths[path].post;
  assert.deepEqual(operation['x-required-permissions'], ['applications.disable', 'grants.revoke']);
  assert.equal(operation['x-persisted-mfa-max-age-exclusive-seconds'], 300);
  assert.deepEqual(operation.security, [{ BrowserSession: [] }]);
  for (const name of ['If-Match', 'Idempotency-Key', 'X-CSRF-TOKEN']) {
    assert.equal(operation.parameters.find(parameter => parameter.name === name).required, true);
  }
  for (const name of ['ETag', 'Location']) assert.equal(operation.responses['202'].headers[name].required, true);
  assert.equal(browserStatus.paths['/bff/api/v1/retired-applications'].get['x-required-permission'], 'applications.read');
  for (const mutate of [op => { delete op['x-required-permissions']; },
    op => { op['x-required-permissions'] = ['applications.disable']; },
    op => { op['x-required-permissions'] = ['grants.revoke']; },
    op => { op.parameters = op.parameters.filter(parameter => parameter.name !== 'Idempotency-Key'); },
    op => { op.parameters = op.parameters.filter(parameter => parameter.name !== 'If-Match'); }]) {
    const candidate = structuredClone(browserStatus);
    mutate(candidate.paths[path].post);
    assert.throws(() => securityCompatibility(browserStatus, candidate, 'bff'), ContractViolation);
  }
});

test('Given controlled deletion When body authority or job receipt semantics drift Then inventory rejects the boundary', () => {
  const path = '/bff/api/v1/users/{id}', job = path + '/deletion-job';
  for (const [route, method] of [[path, 'delete'], [job + '/resume', 'post']]) {
    const selected = browserStatus.paths[route][method];
    assert.equal(selected['x-required-permission'], 'users.delete');
    assert.equal(selected['x-persisted-mfa-max-age-exclusive-seconds'], 300);
    assert.equal(selected.requestBody, undefined);
    for (const mutate of [
      op => { op.requestBody = { required: true, content: {} }; },
      op => { op['x-required-permission'] = 'users.write'; },
      op => { delete op['x-persisted-mfa-max-age-exclusive-seconds']; },
      op => { op.parameters = op.parameters.filter(p => p.name !== 'If-Match'); },
      op => { op.parameters.push({ name: 'Idempotency-Key', in: 'header', required: true }); },
      op => { delete op.responses['202'].headers.Location; },
      op => { op.responses['202'].headers.ETag = { required: true }; }
    ]) {
      const changed = structuredClone(browserStatus);
      mutate(changed.paths[route][method]);
      assert.throws(() => inventory(changed, 'bff'), ContractViolation);
    }
  }
  const changed = structuredClone(browserStatus);
  changed.paths['/bff/api/v1/users/deletion/antiforgery/token'].get['x-required-permission'] = 'users.disable';
  assert.throws(() => inventory(changed, 'bff'), ContractViolation);
});
