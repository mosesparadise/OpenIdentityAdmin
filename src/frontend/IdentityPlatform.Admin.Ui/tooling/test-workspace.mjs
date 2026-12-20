import { build } from 'esbuild';
import { mkdtemp, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { pathToFileURL } from 'node:url';
import { auditChoices } from './audit-choices.mjs';

const root = await mkdtemp(path.join(tmpdir(), 'workspace-render-'));
try {
  const outfile = path.join(root, 'render.cjs');
  await build({ entryPoints: ['tests/workspace.test.tsx'], bundle: true, platform: 'node',
    jsx: 'automatic', define: auditChoices, outfile });
  await import(pathToFileURL(outfile));
} finally {
  await rm(root, { recursive: true, force: true });
}
