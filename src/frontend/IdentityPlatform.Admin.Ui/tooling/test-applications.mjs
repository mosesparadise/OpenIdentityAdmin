import { build, transform } from 'esbuild';
import { readFile, writeFile, mkdtemp, rm, mkdir, symlink } from 'node:fs/promises';
import { execFileSync } from 'node:child_process';
import os from 'node:os';
import path from 'node:path';
const scratch = await mkdtemp(path.join(os.tmpdir(), 'admin-application-tests-'));
try {
  const modules = {
    page: "Features/Collection/observation.ts",
    controller: "Features/Collection/controller.ts",
    observation: "Features/Applications/observation.ts",
    roles: "Features/Roles/observation.ts",
    users: "Features/Users/observation.ts",
    userEnglish: "Features/Users/english.ts",
    profile: "Features/Users/profile.ts",
    profileController: "Features/Users/profileController.ts"
  };
  for (const [name, file] of Object.entries(modules)) {
    const source = (await readFile(file, 'utf8')).replace('"../Collection/observation"', '"./page.mjs"')
      .replace('"./observation"', '"./users.mjs"').replace('"./english"', '"./userEnglish.mjs"').replace('"./profile"', '"./profile.mjs"')
      .replace('"../Applications/Editor/input"', '"./input.mjs"');
    await writeFile(path.join(scratch, name + '.mjs'), (await transform(source, { loader: 'ts', target: 'es2022' })).code);
  }
  for (const [name, feature] of [['client', 'Applications'], ['user-client', 'Users'], ['role-client', 'Roles']]) {
    await build({ entryPoints: [`Features/${feature}/client.ts`], outfile: path.join(scratch, name + '.mjs'), bundle: true, platform: 'node', format: 'esm' });
  }
  for (const [name, file] of [['input', 'Applications/Editor/input'], ['profile-client', 'Users/profileClient'], ['create-role', 'Roles/createRole'], ['membership', 'Users/memberships'], ['disablement', 'Users/disablement'], ['claims', 'Users/claims'], ['deletion', 'Users/deletion'], ['permissions', 'Roles/permissions']]) {
    await build({ entryPoints: [`Features/${file}.ts`], outfile: path.join(scratch, name + '.mjs'), bundle: true, platform: 'node', format: 'esm' });
  }
  await symlink(path.resolve('node_modules'), path.join(scratch, 'node_modules'), 'dir');
  await build({ stdin: { contents: 'export { UsersWorkspace } from "./Features/Users/UsersPanel"; export { UserTable } from "./Features/Users/UserTable";', resolveDir: process.cwd() },
    outfile: path.join(scratch, 'views.mjs'), bundle: true, platform: 'node', format: 'esm', jsx: 'automatic', external: ['react', 'react-dom', 'react/jsx-runtime'] });
  await writeFile(path.join(scratch, 'applications.test.mjs'), await readFile('tests/applications.test.mjs'));
  await writeFile(path.join(scratch, 'users.test.mjs'), await readFile('tests/users.test.mjs'));
  await writeFile(path.join(scratch, 'claims.test.mjs'), await readFile('tests/claims.test.mjs'));
  await writeFile(path.join(scratch, 'deletion.test.mjs'), await readFile('tests/deletion.test.mjs'));
  await writeFile(path.join(scratch, 'permissions.test.mjs'), await readFile('tests/permissions.test.mjs'));
  const report = execFileSync(process.execPath, ['--test', '--experimental-test-coverage', '--test-coverage-lines=95',
    '--test-coverage-branches=90', '--test-coverage-functions=100', `--test-coverage-include=${scratch}/{observation,controller,page,users,roles,userEnglish,profile,profileController}.mjs`,
    '--test-reporter=tap', '--test-reporter-destination=stdout', '--test-reporter=junit',
    `--test-reporter-destination=${path.join(scratch, 'applications.xml')}`, path.join(scratch, 'applications.test.mjs'), path.join(scratch, 'users.test.mjs'), path.join(scratch, 'claims.test.mjs'), path.join(scratch, 'permissions.test.mjs'), path.join(scratch, 'deletion.test.mjs')], { encoding: 'utf8', timeout: 30_000 });
  const expected = JSON.parse(await readFile('../../../eng/admin-ui/application-test-identities.json', 'utf8'));
  if (!report.includes(`# tests ${expected.length}\n`) || !report.includes(`# pass ${expected.length}\n`) || !/^# skipped 0$/m.test(report) || !/^# todo 0$/m.test(report))
    throw new Error('Unexpected frontend test inventory');
  const covered = [...report.matchAll(/^#\s+(controller|observation|page|users|roles|userEnglish|profile|profileController)\.mjs\s+\|/gm)].map(match => match[1]).sort();
  if (JSON.stringify(covered) !== JSON.stringify(Object.keys(modules).sort())) throw new Error('Missing critical-module coverage');
  await mkdir('test-results', { recursive: true });
  await writeFile('test-results/applications.xml', await readFile(path.join(scratch, 'applications.xml'))); await writeFile('test-results/applications.tap', report.replaceAll(scratch, '<compiled-applications>'));
  console.log(report);
} finally { await rm(scratch, { recursive: true, force: true }); }
