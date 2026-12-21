// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Plays the recordings of one plugin folder with the stand-in replay and prints PASS or FAIL for each.
 * Usage: node --experimental-vm-modules test/replay-cli.mjs <plugin folder> [recording.json ...]
 * Without recording files every file of <plugin folder>/recordings is played. The exit code is 1 when a recording fails.
 */
import { readdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { runRecording } from './replay.mjs';

const [folder, ...files] = process.argv.slice(2);
if (folder === undefined) {
  console.error('usage: node --experimental-vm-modules test/replay-cli.mjs <plugin folder> [recording.json ...]');
  process.exit(2);
}
const pluginDir = resolve(folder);
const recordings = files.length > 0
  ? files.map((file) => resolve(file))
  : readdirSync(join(pluginDir, 'recordings')).filter((file) => file.endsWith('.json')).sort().map((file) => join(pluginDir, 'recordings', file));

let failed = 0;
for (const file of recordings) {
  const failures = await runRecording(pluginDir, JSON.parse(readFileSync(file, 'utf8')));
  console.log(`${failures.length === 0 ? 'PASS' : 'FAIL'} ${file}`);
  for (const failure of failures) console.log(`  ${failure.replaceAll('\n', '\n  ')}`);
  if (failures.length > 0) failed += 1;
}
process.exit(failed > 0 ? 1 : 0);
