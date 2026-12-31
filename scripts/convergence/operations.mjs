/** Compare enabled test-host documents against the reviewed management operation table. */
function requireValue(condition, message) {
  if (!condition) throw new Error(message);
}

function index(document, expectedPaths) {
  const operations = new Map();
  const ids = new Set();
  requireValue(Object.keys(document.paths).length === expectedPaths, 'Unexpected management path count');
  for (const [path, item] of Object.entries(document.paths)) {
    for (const [verb, operation] of Object.entries(item)) {
      const key = verb.toUpperCase() + ' ' + path;
      requireValue(['get', 'post', 'put', 'delete'].includes(verb) && !operations.has(key), 'Unexpected method ' + key);
      requireValue(typeof operation.operationId === 'string' && /^[A-Za-z][A-Za-z0-9]*$/.test(operation.operationId) &&
        !ids.has(operation.operationId), 'Missing or duplicate ID ' + key);
      operations.set(key, operation);
      ids.add(operation.operationId);
    }
  }
  return operations;
}

function compare(operations, key, id, browser, paired, permission, list, age) {
  const op = operations.get(key);
  requireValue(op && op.operationId === id, 'Missing or unexpected operation ' + key + ' ' + id);
  operations.delete(key);
  const status = browser && key === 'GET /bff/session';
  const session = { BrowserSession: [] };
  const expected = {
    security: browser ? (status ? [{}, session] : [session]) : [{ AdminBearer: [] }],
    'x-browser-session-status': status ? true : undefined,
    'x-downstream-api-version': browser && paired ? 1 : undefined,
    'x-required-permission': permission === '-' ? undefined : permission,
    'x-required-permissions': list === '-' ? undefined : list.split(', '),
    'x-persisted-mfa-max-age-exclusive-seconds': age === '-' ? undefined : 300
  };
  for (const [field, value] of Object.entries(expected)) {
    requireValue(JSON.stringify(op[field]) === JSON.stringify(value), id + ' differs on ' + field);
  }
}

export function reconcile(api, browser, table) {
  const scheme = api.components?.securitySchemes?.AdminBearer;
  const session = browser.components?.securitySchemes?.BrowserSession;
  requireValue(scheme?.type === 'http' && scheme.scheme === 'bearer', 'Invalid AdminBearer definition');
  requireValue(session?.type === 'apiKey' && session.in === 'cookie' &&
    session.name === '__Host-identity-admin-session', 'Invalid BrowserSession definition');
  const bearer = index(api, 50);
  const cookie = index(browser, 62);
  requireValue(bearer.size === 75 && cookie.size === 87, 'Unexpected operation count');
  const rows = table.trimEnd().split('| --- | --- | --- | --- | --- | --- |\n');
  requireValue(rows.length === 2, 'Missing or duplicate operation table');
  let paired = 0;
  for (const line of rows[1].split('\n')) {
    const columns = line.split(' | ');
    requireValue(line.startsWith('| ') && line.endsWith(' |') && columns.length === 6, 'Invalid operation row');
    const [key, bffId, apiId, permission, list, age] = line.slice(2, -2).split(' | ');
    const both = bffId !== '-' && apiId !== '-';
    requireValue(['-', '300'].includes(age) && (bffId !== '-' || apiId !== '-'), 'Invalid operation metadata');
    if (bffId !== '-') compare(cookie, key, bffId, true, both, permission, list, age);
    if (apiId !== '-') compare(bearer, both ? key.replace(' /bff/', ' /') : key, apiId, false, both, permission, list, age);
    if (both) paired++;
  }
  requireValue(paired === 74 && !cookie.size && !bearer.size, 'Incomplete operation table');
  return { paired, browserOnly: 13, apiOnly: 1, runtimeAccessVerified: false, releaseApproved: false };
}
