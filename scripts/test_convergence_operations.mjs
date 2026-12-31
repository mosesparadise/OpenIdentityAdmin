/** Run with the two test-host exports from this core job, before any release inference. */
import { readFileSync } from 'node:fs';
import { reconcile } from './convergence/operations.mjs';

const read = relative => readFileSync(new URL('../' + relative, import.meta.url), 'utf8');
const api = JSON.parse(read('artifacts/contracts/api-v1.management.json'));
const browser = JSON.parse(read('artifacts/contracts/bff-v1.browser.json'));
const table = read('specs/081-release-convergence/operations.md');

function reject(name, expected, change) {
  const input = { api: structuredClone(api), browser: structuredClone(browser), table };
  change(input);
  try {
    reconcile(input.api, input.browser, input.table);
  } catch (error) {
    if (!error.message.includes(expected)) throw error;
    return;
  }
  throw new Error('Unexpected acceptance of ' + name);
}

const result = reconcile(api, browser, table);
const apps = '/bff/api/v1/applications';
const retirement = apps + '/{id}/retirement';
reject('wrong bearer scheme', 'differs on security', data => { data.api.paths['/api/v1/applications'].get.security = [{ BrowserSession: [] }]; });
reject('anonymous write', 'differs on security', data => { data.browser.paths[apps].post.security = [{}]; });
reject('missing downstream marker', 'differs on x-downstream-api-version', data => { delete data.browser.paths[apps].get['x-downstream-api-version']; });
reject('swapped permission', 'differs on x-required-permission', data => { data.api.paths['/api/v1/applications'].get['x-required-permission'] = 'applications.write'; });
reject('reduced permissions', 'differs on x-required-permissions', data => { data.browser.paths[retirement].post['x-required-permissions'].pop(); });
reject('older MFA allowed', 'differs on x-persisted-mfa-max-age-exclusive-seconds', data => { data.api.paths['/api/v1/applications/{id}/retirement'].post['x-persisted-mfa-max-age-exclusive-seconds'] = 301; });
reject('session without status marker', 'differs on x-browser-session-status', data => { delete data.browser.paths['/bff/session'].get['x-browser-session-status']; });
reject('duplicate identifier', 'Missing or duplicate ID', data => { data.browser.paths[apps].post.operationId = data.browser.paths[apps].get.operationId; });
reject('missing probe', 'Unexpected management path count', data => { delete data.api.paths['/api/v1/audit-events/session-access']; });
reject('missing local route', 'Unexpected management path count', data => { delete data.browser.paths[apps + '/antiforgery']; });
reject('duplicate row', 'Missing or unexpected operation', data => { data.table += data.table.trimEnd().split('\n').at(-1); });
reject('missing row', 'Incomplete operation table', data => { data.table = data.table.trimEnd().split('\n').slice(0, -1).join('\n'); });
reject('wrong bearer type', 'Invalid AdminBearer definition', data => { data.api.components.securitySchemes.AdminBearer.type = 'apiKey'; });
reject('cookie replaced by header', 'Invalid BrowserSession definition', data => { data.browser.components.securitySchemes.BrowserSession.in = 'header'; });
reject('blank identifiers', 'Missing or duplicate ID', data => {
  data.browser.paths[apps].get.operationId = '';
  data.table = data.table.replace('ListBrowserApplications', '');
});
reject('substituted route', 'Missing or unexpected operation', data => {
  data.api.paths['/api/v1/substitution'] = data.api.paths['/api/v1/applications'];
  delete data.api.paths['/api/v1/applications'];
});
console.log(JSON.stringify(result));
