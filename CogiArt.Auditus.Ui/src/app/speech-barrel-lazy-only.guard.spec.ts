// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readdirSync, readFileSync } from 'fs';
import { dirname, join, relative } from 'path';
import { fileURLToPath } from 'url';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const BARREL_IMPORT = /from\s+'@cogiart\/common\/speech'/;
const LAZY_ALLOWED: readonly string[] = [
  'presentation/surface/assistant-bar/assistant-bar.component.ts',
  'presentation/workplace/settings/settings.component.ts',
];
const IGNORED_FOLDER = 'testing';
const SPEC_SUFFIX = '.spec.ts';
const RULE =
  'The barrel @cogiart/common/speech re-exports the speech cards, which a bundler cannot drop, so an eager file that imports it pulls ' +
  'about 90 kB of cards into the initial bundle. Import from the deep entry (for example @cogiart/common/speech/output/speech-output.controller); ' +
  'only the lazily loaded assistant bar (@defer in the shell template) and settings page may use the barrel.';

function sourceFiles(folder: string): string[] {
  return readdirSync(folder, { withFileTypes: true }).flatMap((entry) => {
    const path = join(folder, entry.name);
    if (entry.isDirectory()) {
      return entry.name === IGNORED_FOLDER ? [] : sourceFiles(path);
    }
    return entry.name.endsWith('.ts') && !entry.name.endsWith(SPEC_SUFFIX) ? [path] : [];
  });
}

describe('the speech barrel of CogiArt.Common stays out of the initial bundle', () => {
  const files = sourceFiles(APP_ROOT).map((path) => relative(APP_ROOT, path).replace(/\\/g, '/'));

  it('scans the application sources', () => {
    expect(files).toContain('application/assistant/assistant-speech.service.ts');
  });

  it('only the lazily loaded files import the barrel', () => {
    const offenders = files.filter((name) => BARREL_IMPORT.test(readFileSync(join(APP_ROOT, name), 'utf8')) && !LAZY_ALLOWED.includes(name));

    expect({ offenders, rule: RULE }).toEqual({ offenders: [], rule: RULE });
  });

  it('the allowed files exist and still use the barrel', () => {
    const stale = LAZY_ALLOWED.filter((name) => !files.includes(name) || !BARREL_IMPORT.test(readFileSync(join(APP_ROOT, name), 'utf8')));

    expect(stale).toEqual([]);
  });
});
