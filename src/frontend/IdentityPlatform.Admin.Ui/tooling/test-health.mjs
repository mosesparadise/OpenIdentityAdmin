import { transform } from 'esbuild';
import { readFile, writeFile, mkdtemp, rm, mkdir, symlink } from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import { auditChoices } from './audit-choices.mjs';
import { runModuleTests } from './test-modules.mjs';

const scratch = await mkdtemp(path.join(os.tmpdir(), 'admin-health-tests-'));
const modules = ['client', 'investigation', 'evaluation', 'english'];
try {
  await symlink(path.resolve('node_modules'), path.join(scratch, 'node_modules'), 'dir');
  for (const file of [...modules.map(name => 'ConfigurationHealth/' + name), 'Audit/client', 'Audit/english', 'Applications/Editor/input', 'Applications/Editor/validationText', 'Applications/Editor/client', 'Collection/observation']) {
    const source = (await readFile('Features/' + file + '.ts', 'utf8')).replace(/from "(\.[^"]+)"/g, 'from "$1.mjs"');
    const destination = path.join(scratch, file + '.mjs');
    await mkdir(path.dirname(destination), { recursive: true });
    await writeFile(destination, (await transform(source, { loader: 'ts', target: 'es2022', define: auditChoices })).code);
  }
  await runModuleTests(scratch, 'health', 'ConfigurationHealth', modules);
} finally { await rm(scratch, { recursive: true, force: true }); }
