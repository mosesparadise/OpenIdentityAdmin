import { transform, build } from 'esbuild';
import { readFile, writeFile, mkdtemp, rm, mkdir, symlink } from 'node:fs/promises';
import { runModuleTests } from './test-modules.mjs';
import os from 'node:os';
import path from 'node:path';
const scratch = await mkdtemp(path.join(os.tmpdir(), 'admin-scope-tests-'));
const modules = ['observation', 'controller', 'client'];
try {
  await symlink(path.resolve('node_modules'), path.join(scratch, 'node_modules'), 'dir');
  for (const file of [...modules.map(name => `Applications/Editor/Scopes/${name}`), 'Catalogue/input', 'Catalogue/validationText', 'Catalogue/observation', 'Catalogue/client', 'Applications/Editor/input', 'Applications/Editor/validationText', 'Applications/Editor/observation', 'Applications/Editor/client']) {
    const source = (await readFile(`Features/${file}.ts`, 'utf8')).replace(/from "(\.[^"]+)"/g, 'from "$1.mjs"');
    const destination = path.join(scratch, `${file}.mjs`); await mkdir(path.dirname(destination), { recursive: true });
    await writeFile(destination, (await transform(source, { loader: 'ts', target: 'es2022' })).code);
  }
  await build({ stdin: { contents: 'export { ScopePanel } from "./Features/Applications/Editor/Scopes/ScopePanel"; export { ConsentPanel } from "./Features/Applications/Editor/Consent/ConsentPanel"; export { population } from "./Features/Applications/Editor/Consent/client";', resolveDir: process.cwd() }, outfile: path.join(scratch, 'views.mjs'), bundle: true, platform: 'node', format: 'esm', jsx: 'automatic', external: ['react', 'react-dom', 'react-dom/server', 'react/jsx-runtime'] });
  await runModuleTests(scratch, 'scopes', 'Applications/Editor/Scopes', modules);
} finally { await rm(scratch, { recursive: true, force: true }); }
