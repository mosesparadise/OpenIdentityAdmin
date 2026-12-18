import { readFile } from 'node:fs/promises';

// Use the same approved labels for the shipped controls and the transport regression tests.
const contract = JSON.parse(await readFile(new URL('../../IdentityPlatform.Admin.Contracts/generated/bff-v1.browser.json', import.meta.url), 'utf8'));
const audit = contract.paths['/bff/api/v1/audit-events'].get.parameters;
const choices = name => JSON.stringify(audit.find(field => field.name === name).schema.enum);
export const auditChoices = { AUDIT_ACTIONS: choices('action'), AUDIT_OUTCOMES: choices('outcome') };
