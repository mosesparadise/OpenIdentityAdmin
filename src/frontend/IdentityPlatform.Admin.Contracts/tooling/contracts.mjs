import { isDeepStrictEqual } from 'node:util';

const methods = new Set(['get', 'put', 'post', 'delete', 'patch', 'head', 'options', 'trace']);
export class ContractViolation extends Error {}

function forbidReferences(value) {
  if (!value || typeof value !== 'object') return;
  if ('$ref' in value) throw new ContractViolation('Referenced header semantics require explicit compatibility support');
  for (const child of Object.values(value)) forbidReferences(child);
}

export function inventory(document, surface, allowEmpty = false) {
  if (!/^3\.1\.\d+$/.test(document.openapi) || document.info?.version !== '1') throw new ContractViolation('Unsupported contract version');
  function inspect(value) {
    if (!value || typeof value !== 'object') return;
    for (const [key, child] of Object.entries(value)) {
      if (key === '$dynamicRef' || key === '$dynamicAnchor') throw new ContractViolation('Unsupported dynamic schema resolution');
      if (key === '$ref' && (typeof child !== 'string' || !child.startsWith('#/'))) throw new ContractViolation('External references forbidden');
      inspect(child);
    }
  }
  inspect(document);
  if (document.components?.pathItems) throw new ContractViolation('Unsupported reusable path items');
  const prefix = surface === 'bff' ? '/bff/api/v1/' : '/api/v1/';
  const operations = new Map();
  const ids = new Set();
  for (const [route, item] of Object.entries(document.paths ?? {})) {
    if (item.parameters?.some(p => p.in === 'header' || '$ref' in p)) throw new ContractViolation('Path-level header semantics require explicit compatibility support');
    const status = surface === 'bff' && route === '/bff/session';
    if (!status && !route.startsWith(prefix)) throw new ContractViolation('Route outside management surface');
    for (const [method, op] of Object.entries(item)) {
      if (!methods.has(method)) continue;
      for (const parameter of op.parameters ?? []) {
        if ('$ref' in parameter) throw new ContractViolation('Referenced parameters require explicit compatibility support');
        if (parameter.in === 'header') forbidReferences(parameter);
      }
      for (const response of Object.values(op.responses ?? {})) {
        if ('$ref' in response) throw new ContractViolation('Referenced responses require explicit compatibility support');
        forbidReferences(response.headers);
      }
      if (!op.operationId || ids.has(op.operationId)) throw new ContractViolation('Missing or duplicate operation ID');
      ids.add(op.operationId);
      if (status) {
        requireBrowserStatus(op, method);
        operations.set(`${method} ${route}`, op);
        continue;
      }
      const proof = surface === 'bff' && localTokens.get(route);
      if (proof) {
        requireLocalToken(op, method, item, proof);
        operations.set(`${method} ${route}`, op);
        continue;
      }
      const scheme = surface === 'bff' ? 'BrowserSession' : 'AdminBearer';
      if (!isDeepStrictEqual(op.security, [{ [scheme]: [] }])) throw new ContractViolation('Missing or weakened authentication requirement');
      if (typeof op['x-required-permission'] !== 'string' || !op['x-required-permission']) throw new ContractViolation('Missing permission');
      if (surface === 'bff' && op['x-downstream-api-version'] !== 1) throw new ContractViolation('Missing explicit downstream mapping');
      const deletion = deletionOperations.get(`${method} ${route.slice(prefix.length)}`);
      if (deletion) requireAccountDeletion(op, deletion, surface);
      if (route === prefix + 'roles/{id}/permissions') requireRolePermissions(op, method, surface);
      if (['put', 'patch', 'delete', 'post'].includes(method)) {
        const versionedPost = ['applications/{id}/secret-replacements', 'applications/{id}/clone', 'applications/{id}/retirement',
          'users/{id}/deletion-job/resume', 'users/{id}/claims', 'users/{id}/roles', 'users/{id}/roles/removals', 'users/{id}/disable', 'users/{id}/unlock'].some(path => route === prefix + path);
        const names = method === 'post' && !versionedPost ? [] : ['If-Match'];
        if (surface === 'bff') names.push('X-CSRF-TOKEN');
        for (const name of names) {
          if (!op.parameters?.some(p => p.in === 'header' && p.name.toLowerCase() === name.toLowerCase() && p.required === true)) throw new ContractViolation('Missing concurrency/antiforgery precondition');
        }
      }
      operations.set(`${method} ${route}`, op);
    }
  }
  if (!allowEmpty && operations.size === 0) throw new ContractViolation('Empty representative operation inventory');
  const schemes = document.components?.securitySchemes;
  if (operations.size || (schemes && Object.keys(schemes).length)) {
    if (surface === 'bff') {
      if (Object.keys(schemes ?? {}).join() !== 'BrowserSession' || schemes.BrowserSession.type !== 'apiKey' || schemes.BrowserSession.in !== 'cookie') throw new ContractViolation('Browser contract must contain only cookie authentication');
    } else if (schemes?.AdminBearer?.type !== 'http' || schemes.AdminBearer.scheme !== 'bearer') throw new ContractViolation('Downstream contract must use bearer authentication');
  }
  return operations;
}

export function securityCompatibility(previous, current, surface, allowEmpty = false) {
  const before = inventory(previous, surface, allowEmpty), after = inventory(current, surface, allowEmpty);
  if (before.size && !isDeepStrictEqual(previous.components?.securitySchemes, current.components?.securitySchemes)) throw new ContractViolation('Authentication definition changed');
  for (const [key, old] of before) {
    const next = after.get(key);
    if (!next) throw new ContractViolation('Removed operation');
    for (const property of ['operationId', 'security', 'x-required-permission', 'x-required-permissions', 'x-downstream-api-version', 'x-browser-session-status', 'x-persisted-mfa-max-age-exclusive-seconds']) {
      if (!isDeepStrictEqual(old[property], next[property])) throw new ContractViolation(`Changed ${property}`);
    }
    // Header semantics need explicit review even where generic schema diff calls a relaxation additive.
    const headers = op => (op.parameters ?? []).filter(p => p.in === 'header');
    if (!isDeepStrictEqual(headers(old), headers(next))) throw new ContractViolation('Request precondition/header contract changed');
    for (const [status, response] of Object.entries(old.responses ?? {})) {
      if (!isDeepStrictEqual(response.headers, next.responses?.[status]?.headers)) throw new ContractViolation('Response header contract changed');
    }
  }
  return after.size;
}

// This one public local read is not a management API or downstream permission decision.
function requireBrowserStatus(op, method) {
  if (method !== 'get' || op.operationId !== 'ReadBrowserSession' || op['x-browser-session-status'] !== true ||
      !isDeepStrictEqual(op.security, [{}, { BrowserSession: [] }]) || op.requestBody || op.parameters?.length ||
      op['x-required-permission'] !== undefined || op['x-downstream-api-version'] !== undefined) {
    throw new ContractViolation('Invalid local browser status boundary');
  }
  if (Object.keys(op.responses ?? {}).sort().join() !== '200,400,503') throw new ContractViolation('Missing status failure outcomes');
  for (const response of Object.values(op.responses)) {
    if (response.headers?.['Cache-Control']?.schema?.const !== 'no-store') throw new ContractViolation('Status response can be cached');
  }
}

// Each proof is a local authenticated read. Its documentation visibility, operation and native response are fixed per route.
const localTokens = new Map([
  ['/bff/api/v1/applications/antiforgery', { operation: 'GetApplicationAntiforgeryToken', schema: 'ApplicationAntiforgeryToken' }],
  ['/bff/api/v1/scopes/antiforgery', { operation: 'GetCatalogueAntiforgeryScope', schema: 'CatalogueAntiforgeryToken' }],
  ['/bff/api/v1/audiences/antiforgery', { operation: 'GetCatalogueAntiforgeryAudience', schema: 'CatalogueAntiforgeryToken' }],
  ['/bff/api/v1/roles/permissions/antiforgery/token', { operation: 'GetBrowserRolePermissionAntiforgery', schema: 'RoleAntiforgeryToken', permission: 'roles.permissions', permissions: ['roles.permissions', 'administrators.assign'] }],
  ['/bff/api/v1/authorizations/antiforgery/token', { operation: 'GetBrowserAccessAntiforgery', schema: 'AccessAntiforgeryToken', permission: 'grants.revoke' }],
  ['/bff/api/v1/roles/antiforgery/token', { operation: 'GetBrowserRoleAntiforgery', schema: 'RoleAntiforgeryToken', permission: 'roles.write' }],
  ['/bff/api/v1/users/deletion/antiforgery/token', { operation: 'GetBrowserAccountDeletionAntiforgery', schema: 'UserAntiforgeryToken', permission: 'users.delete' }],
  ['/bff/api/v1/users/claims/antiforgery/token', { operation: 'GetBrowserUserClaimAntiforgery', schema: 'UserAntiforgeryToken', permission: 'users.write' }],
  ['/bff/api/v1/users/disable/antiforgery/token', { operation: 'GetBrowserDisableUserAntiforgery', schema: 'UserAntiforgeryToken', permission: 'users.disable' }],
  ['/bff/api/v1/users/unlock/antiforgery/token', { operation: 'GetBrowserUnlockUserAntiforgery', schema: 'UserAntiforgeryToken', permission: 'users.unlock' }],
  ['/bff/api/v1/users/recovery-requests/antiforgery/token', { operation: 'GetBrowserUserRecoveryAntiforgery', schema: 'UserAntiforgeryToken', permission: 'users.recovery' }],
  ['/bff/api/v1/users/antiforgery/token', { operation: 'GetBrowserUserAntiforgery', schema: 'UserAntiforgeryToken', permission: 'users.write' }]
]);

function requireLocalToken(op, method, item, proof) {
  if (item.parameters?.length || method !== 'get' || op.operationId !== proof.operation ||
      !isDeepStrictEqual(op.security, [{ BrowserSession: [] }]) || op.requestBody || op.parameters?.length ||
      op['x-required-permission'] !== proof.permission || !isDeepStrictEqual(op['x-required-permissions'], proof.permissions) || op['x-downstream-api-version'] !== undefined ||
      Object.keys(op.responses ?? {}).sort().join() !== '200,400,401,503') {
    throw new ContractViolation('Invalid local antiforgery acquisition boundary');
  }
  for (const response of Object.values(op.responses)) {
    if (response.headers?.['Cache-Control']?.schema?.const !== 'no-store') throw new ContractViolation('Cacheable native request token');
  }
  if (op.responses['200'].content?.['application/json']?.schema?.$ref !== `#/components/schemas/${proof.schema}`) {
    throw new ContractViolation('Unexpected antiforgery response');
  }
}

// Preparation admits an issuer-confirmed command; it neither executes a grant change nor accepts credentials.
function requireRolePermissions(op, method, surface) {
  const browser = surface === 'bff';
  const operation = method === 'get' ? browser ? 'GetBrowserRolePermissions' : 'GetRolePermissions'
    : browser ? 'PrepareBrowserRolePermissionChange' : 'PrepareRolePermissionChange';
  const statuses = method === 'get' ? '200,400,401,403,404,503' : '202,400,401,403,404,409,412,428,503';
  if (!['get', 'put'].includes(method) || op.operationId !== operation ||
      op['x-required-permission'] !== 'roles.permissions' ||
      !isDeepStrictEqual(op['x-required-permissions'], ['roles.permissions', 'administrators.assign']) ||
      op['x-persisted-mfa-max-age-exclusive-seconds'] !== undefined ||
      Object.keys(op.responses ?? {}).sort().join() !== statuses) throw new ContractViolation('Invalid role permission preparation boundary');
  for (const response of Object.values(op.responses)) {
    if (response.headers?.['Cache-Control']?.schema?.const !== 'no-store') throw new ContractViolation('Cacheable role permission decision');
  }
  const success = op.responses[method === 'get' ? '200' : '202'];
  if (success.headers?.Location || (method === 'put' && success.headers?.ETag)) throw new ContractViolation('Unexpected pending-command headers');
  if (method === 'get' && success.headers?.ETag?.required !== true) throw new ContractViolation('Missing role review version');
}

const deletionOperations = new Map([
  ['get users/{id}/deletion', { api: 'GetAccountDeletionReview', browser: 'GetBrowserAccountDeletionReview', schema: 'AccountStatus' }],
  ['delete users/{id}', { api: 'DeleteAccount', browser: 'DeleteBrowserAccount', schema: 'AccountDeletionReceipt', write: true }],
  ['get users/{id}/deletion-job', { api: 'GetAccountDeletionStatus', browser: 'GetBrowserAccountDeletionStatus', schema: 'AccountDeletionStatus' }],
  ['post users/{id}/deletion-job/resume', { api: 'ResumeAccountDeletion', browser: 'ResumeBrowserAccountDeletion', schema: 'AccountDeletionReceipt', write: true }]
]);

// Deletion admission and resumption share one protected, bodyless conditional boundary; reads retain distinct versions.
function requireAccountDeletion(op, expected, surface) {
  const browser = surface === 'bff', write = expected.write === true;
  const statuses = write ? '202,400,401,403,404,409,412,428,503'
    : expected.schema === 'AccountDeletionStatus' ? '200,400,401,403,404,503' : '200,400,401,403,404,409,503';
  if (op.operationId !== expected[browser ? 'browser' : 'api'] || op['x-required-permission'] !== 'users.delete' ||
      op['x-persisted-mfa-max-age-exclusive-seconds'] !== (write ? 300 : undefined) || op.requestBody ||
      Object.keys(op.responses ?? {}).sort().join() !== statuses) throw new ContractViolation('Invalid controlled deletion boundary');
  const required = write ? browser ? ['If-Match', 'X-CSRF-TOKEN', 'id'] : ['If-Match', 'id'] : ['id'];
  if (!isDeepStrictEqual((op.parameters ?? []).map(p => p.name).sort(), required) || op.parameters.some(p => p.required !== true)) {
    throw new ContractViolation('Invalid deletion preconditions');
  }
  for (const response of Object.values(op.responses)) {
    if (response.headers?.['Cache-Control']?.schema?.const !== 'no-store') throw new ContractViolation('Cacheable deletion decision');
  }
  const success = op.responses[write ? '202' : '200'];
  if (success.content?.['application/json']?.schema?.$ref !== `#/components/schemas/${expected.schema}`) throw new ContractViolation('Invalid deletion receipt');
  if (write ? success.headers?.ETag || success.headers?.Location?.required !== true
    : success.headers?.Location || success.headers?.ETag?.required !== true) throw new ContractViolation('Invalid deletion success headers');
}
