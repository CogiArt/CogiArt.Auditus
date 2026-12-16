// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { execFileSync } from 'node:child_process';
import { cpSync, mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, relative, sep } from 'node:path';
import { afterAll, beforeAll, describe, expect, it } from 'vitest';
import { PROJECT_ROOT, readText } from './project-files';
import { readZipEntries } from './zip-entries';

const BUILD_SCRIPT = join(PROJECT_ROOT, 'scripts', 'build-store.mjs');
const BUILD_TIMEOUT_MS = 120_000;
const PREFIX = 'distill-channel-vault';
const TARGETS = ['chromium', 'firefox'] as const;
const LOCALES = ['de', 'en', 'fr', 'it'];
const STORE_DESCRIPTION_LIMIT = 132;
const BACKGROUND_MODULE = 'background/service-worker.js';
const OUTPUT_MARKER = '.distill-store-build';
const SOURCE_LIST_FILE = 'SOURCE-FILES.txt';
const FORBIDDEN_ENTRY = /(^|\/)(test|tests|node_modules|__tests__)\/|\.spec\.|\.test\.|\.map$|\.ts$|\.mjs$|(^|\/)package(-lock)?\.json$|(^|\/)tsconfig/;
const SHARED_KEYS = [
  'manifest_version',
  'name',
  'description',
  'version',
  'default_locale',
  'icons',
  'action',
  'options_page',
  'permissions',
  'optional_host_permissions',
  'commands',
  'content_security_policy',
];

type Manifest = Record<string, unknown>;
type Target = (typeof TARGETS)[number];

const version = (JSON.parse(readText('package.json')) as { version: string }).version;
const sharedManifest = JSON.parse(readText('static/manifest.json')) as Manifest;
const outputs: string[] = [];
const packages = new Map<Target, Map<string, Buffer>>();

function build(): string {
  const folder = mkdtempSync(join(tmpdir(), 'distill-store-build-'));
  outputs.push(folder);
  execFileSync(process.execPath, [BUILD_SCRIPT, '--out', folder], { cwd: PROJECT_ROOT, stdio: 'pipe' });
  return folder;
}

function temporaryFolder(): string {
  const folder = mkdtempSync(join(tmpdir(), 'distill-store-guard-'));
  outputs.push(folder);
  return folder;
}

function failure(args: string[], scriptPath = BUILD_SCRIPT): string {
  try {
    execFileSync(process.execPath, [scriptPath, ...args], { cwd: PROJECT_ROOT, stdio: 'pipe' });
  } catch (error) {
    return String((error as { stderr?: Buffer }).stderr ?? '');
  }
  throw new Error('The store build did not refuse.');
}

function copiedProject(sourceList: string, extraStaticFile?: string): string {
  const project = temporaryFolder();
  for (const folder of ['scripts', 'static']) cpSync(join(PROJECT_ROOT, folder), join(project, folder), { recursive: true });
  cpSync(join(PROJECT_ROOT, 'package.json'), join(project, 'package.json'));
  writeFileSync(join(project, SOURCE_LIST_FILE), sourceList);
  if (extraStaticFile !== undefined) writeFileSync(join(project, 'static', extraStaticFile), 'x');
  return join(project, 'scripts', 'build-store.mjs');
}

function staticList(): string {
  return `${treeOf(join(PROJECT_ROOT, 'static')).map((path) => `static/${path}`).join('\n')}\npackage.json\n`;
}

function zipName(target: string): string {
  return `${PREFIX}-${version}-${target}.zip`;
}

function packaged(target: Target): Map<string, Buffer> {
  const entries = packages.get(target);
  if (entries === undefined) throw new Error(`No package for ${target}.`);
  return entries;
}

function manifestOf(target: Target): Manifest {
  return JSON.parse(packaged(target).get('manifest.json')?.toString('utf8') ?? '{}') as Manifest;
}

function treeOf(folder: string): string[] {
  return readdirSync(folder, { recursive: true, withFileTypes: true })
    .filter((entry) => entry.isFile())
    .map((entry) => relative(folder, join(entry.parentPath, entry.name)).split(sep).join('/'))
    .sort();
}

let first = '';
let second = '';

beforeAll(() => {
  first = build();
  second = build();
  for (const target of TARGETS) packages.set(target, readZipEntries(readFileSync(join(first, zipName(target)))));
}, BUILD_TIMEOUT_MS);

afterAll(() => {
  for (const folder of outputs) rmSync(folder, { recursive: true, force: true });
});

describe('store build', () => {
  it('writes one ZIP per target and the AMO source ZIP, named with the version, and nothing else at the top', () => {
    expect(readdirSync(first).sort()).toEqual(
      [OUTPUT_MARKER, ...TARGETS, ...TARGETS.map(zipName), `${PREFIX}-${version}-firefox-source.zip`].sort(),
    );
  });

  it('is deterministic: two builds give the same bytes', () => {
    for (const name of [...TARGETS.map(zipName), `${PREFIX}-${version}-firefox-source.zip`]) {
      expect(readFileSync(join(second, name)).equals(readFileSync(join(first, name)))).toBe(true);
    }
  });

  it('gives Chromium the service worker only and no Firefox settings', () => {
    const manifest = manifestOf('chromium');
    expect(manifest['background']).toEqual({ service_worker: BACKGROUND_MODULE, type: 'module' });
    expect(manifest).not.toHaveProperty('browser_specific_settings');
    expect(manifest['minimum_chrome_version']).toBe(sharedManifest['minimum_chrome_version']);
  });

  it('gives Firefox the event page scripts only and keeps the gecko id, minimum version and data declaration', () => {
    const manifest = manifestOf('firefox');
    expect(manifest['background']).toEqual({ scripts: [BACKGROUND_MODULE], type: 'module' });
    expect(manifest['browser_specific_settings']).toEqual(sharedManifest['browser_specific_settings']);
    expect(manifest).not.toHaveProperty('minimum_chrome_version');
  });

  it.each(TARGETS)('%s keeps permissions, hosts, the fill shortcut, the CSP and every other shared key unchanged', (target) => {
    const manifest = manifestOf(target);
    for (const key of SHARED_KEYS) expect(manifest[key]).toEqual(sharedManifest[key]);
    expect(manifest['commands']).toEqual({
      'fill-current-tab': { suggested_key: { default: 'Ctrl+Shift+F', mac: 'MacCtrl+Shift+F' }, description: '__MSG_commandFill__' },
    });
  });

  it('asks for identical permissions in every target', () => {
    const [chromium, firefox] = TARGETS.map(manifestOf);
    expect(firefox?.['permissions']).toEqual(chromium?.['permissions']);
    expect(firefox?.['optional_host_permissions']).toEqual(chromium?.['optional_host_permissions']);
  });

  it.each(TARGETS)('%s carries the version of package.json', (target) => {
    expect(manifestOf(target)['version']).toBe(version);
    expect(sharedManifest['version']).toBe(version);
  });

  it.each(TARGETS)('%s holds no test file, no source map, no TypeScript, no build file and no node_modules', (target) => {
    const names = [...packaged(target).keys()];
    expect(names).toContain('manifest.json');
    expect(names).toContain(BACKGROUND_MODULE);
    expect(names.filter((name) => FORBIDDEN_ENTRY.test(name))).toEqual([]);
  });

  it.each(TARGETS)('%s matches its unpacked folder file for file', (target) => {
    const folder = join(first, target);
    expect(treeOf(folder)).toEqual([...packaged(target).keys()].sort());
    for (const [name, bytes] of packaged(target)) expect(readFileSync(join(folder, name)).equals(bytes)).toBe(true);
  });

  it.each(TARGETS)('%s ships a store description of at most 132 characters in every language', (target) => {
    for (const locale of LOCALES) {
      const raw = packaged(target).get(`_locales/${locale}/messages.json`)?.toString('utf8') ?? '{}';
      const messages = JSON.parse(raw) as Record<string, { message: string }>;
      const description = messages['extDescription']?.message ?? '';
      expect(description.length).toBeGreaterThan(0);
      expect([...description].length).toBeLessThanOrEqual(STORE_DESCRIPTION_LIMIT);
    }
  });

  it('refuses to empty the extension folder, a parent of it, or a non-empty folder it did not write', () => {
    expect(failure(['--out', PROJECT_ROOT])).toContain('the extension folder or one of its parents');
    expect(failure(['--out', join(PROJECT_ROOT, '..')])).toContain('the extension folder or one of its parents');
    const foreign = temporaryFolder();
    writeFileSync(join(foreign, 'keep.txt'), 'x');
    expect(failure(['--out', foreign])).toContain(`no ${OUTPUT_MARKER}`);
    expect(readFileSync(join(foreign, 'keep.txt'), 'utf8')).toBe('x');
  });

  it.each(['../outside.txt', '/etc/passwd', 'C:/Windows/win.ini', 'static/../package.json', 'static\\manifest.json'])(
    'refuses %s in SOURCE-FILES.txt',
    (path) => {
      expect(failure(['--out', temporaryFolder()], copiedProject(`${staticList()}${path}\n`))).toContain('names an unsafe path');
    },
  );

  it('refuses a file in static/ that is not tracked', () => {
    const script = copiedProject(staticList(), 'stray.txt');
    expect(failure(['--out', temporaryFolder()], script)).toContain('Untracked files in static/');
  });

  it('ships the AMO source ZIP with the lockfile, the build steps and no build output', () => {
    const source = readZipEntries(readFileSync(join(first, `${PREFIX}-${version}-firefox-source.zip`)));
    const names = [...source.keys()];
    for (const required of ['package.json', 'package-lock.json', 'tsconfig.build.json', 'scripts/build-store.mjs', 'LICENSE']) {
      expect(names).toContain(required);
    }
    expect(names.filter((name) => /^(node_modules|dist|store|signing)\//.test(name))).toEqual([]);
    const readme = source.get('AMO-SOURCE-README.md')?.toString('utf8') ?? '';
    expect(readme).toContain('npm ci');
    expect(readme).toContain('npm run build:store');
    expect(readme).toContain(`Node.js ${process.version}`);
  });
});
