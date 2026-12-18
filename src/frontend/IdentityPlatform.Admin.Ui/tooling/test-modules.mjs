import { readFile, writeFile, mkdir } from 'node:fs/promises';
import { execFileSync } from 'node:child_process';
import path from 'node:path';

/** Check every enrolled scenario and compiled critical module independently of the suite aggregate. */
export async function runModuleTests(scratch, suite, directory, modules) {
  const test = suite + '.test.mjs', xml = suite + '.xml';
  await writeFile(path.join(scratch, test), await readFile(path.join('tests', test)));
  let report;
  try {
    report = execFileSync(process.execPath, ['--test', '--experimental-test-coverage',
      '--test-coverage-lines=95', '--test-coverage-branches=90', '--test-coverage-functions=100',
      '--test-coverage-include=' + path.join(scratch, directory, '*.mjs'),
      '--test-reporter=tap', '--test-reporter-destination=stdout', '--test-reporter=junit',
      '--test-reporter-destination=' + path.join(scratch, xml), path.join(scratch, test)], { encoding: 'utf8', timeout: 30000 });
  } catch (error) { console.log(error.stdout); throw new Error(suite + ' tests failed'); }
  const inventory = JSON.parse(await readFile('../../../eng/admin-ui/' + suite + '-test-identities.json', 'utf8'));
  const names = [...report.matchAll(/^# Subtest: (.+)$/gm)].map(match => match[1]);
  if (JSON.stringify(names) !== JSON.stringify(inventory) || !new RegExp('^# pass ' + inventory.length + '$', 'm').test(report) ||
      !/^# skipped 0$/m.test(report) || !/^# todo 0$/m.test(report)) throw new Error(suite + ' test identities differ');
  const coverage = [...report.matchAll(/^#\s+(\w+)\.mjs\s+\|\s+([\d.]+)\s+\|\s+([\d.]+)\s+\|\s+([\d.]+)/gm)];
  if (JSON.stringify(coverage.map(match => match[1]).sort()) !== JSON.stringify([...modules].sort()))
    throw new Error('Missing ' + suite + ' critical-module coverage');
  for (const [, name, lines, branches, functions] of coverage) {
    if (+lines < 95 || +branches < 90 || +functions < 100) throw new Error(name + ' module coverage below required floor');
  }
  await mkdir('test-results', { recursive: true });
  await writeFile(path.join('test-results', xml), await readFile(path.join(scratch, xml)));
  await writeFile('test-results/' + suite + '.tap', report.replaceAll(scratch, '<compiled-' + suite + '>'));
  console.log(report);
}
