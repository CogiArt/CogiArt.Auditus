// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Installs the exact dev dependencies (npm ci) and builds every plugin project of the repository, so that the replay tests have
 * a dist/plugin.js to play. Run it once before `npm test`, and again after a change to a plugin.
 * Start it with `npm run build-all`: npm then names its own path (npm_execpath), which differs between Windows, Linux and macOS.
 */
import { execFileSync } from 'node:child_process';
import { existsSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { PROJECTS } from './projects.mjs';

const NPM_CLI = process.env.npm_execpath ?? join(dirname(process.execPath), 'node_modules', 'npm', 'bin', 'npm-cli.js');

const npm = (cwd, args) => {
  console.log(`${cwd}: npm ${args.join(' ')}`);
  execFileSync(process.execPath, [NPM_CLI, ...args], { cwd, stdio: 'inherit' });
};

for (const project of PROJECTS) {
  if (!existsSync(join(project, 'node_modules'))) npm(project, ['ci']);
  npm(project, ['run', 'build']);
}
