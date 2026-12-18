// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the cookie-only session: the session lives in the HttpOnly cookie of the API. Production code never sets an
 * Authorization header, never names a token, never touches sessionStorage, IndexedDB or document.cookie, and uses
 * localStorage only in the preference store, whose nine keys are the "seen until" timestamp of the dashboard, the chosen microphone and
 * its name, the speech pause, the switch for speech interruption, the talk mode, the offset of the assistant bar, whether it is folded,
 * and the number of the opening of the start greeting used last. The language, the theme and the ids of the opened explanations are
 * kept by the Klacks.Common library in its own store under Distill's prefix, so they keep the keys of earlier versions; every key the
 * library can store (its type KcStorageKey) has exactly one owner under that prefix, the library or Distill. The library's UI sources (common/Klacks.Common) are scanned by the same rules, with its preference store as the only
 * localStorage user, except the entries Distill does not run (LIBRARY_ENTRIES_NOT_RUN: the MCP token card, whose connection example
 * shows the text "Authorization: Bearer <TOKEN>" for the owner to copy); no Distill source may import such an entry.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { DISTILL_STORAGE_PREFIX } from './domain/constants/klacks-common.constants';
import { StorageKeys } from './domain/constants/storage-keys.constants';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const KNOWN_FILE = 'src/app/app.config.ts';
const PREFERENCE_STORE = 'src/app/infrastructure/storage/preference-storage.service.ts';
const LIBRARY_ROOT = resolve(UI_ROOT, '..', 'common', 'Klacks.Common', 'Klacks.Common.Ui', 'src');
const LIBRARY_PREFERENCE_STORE = 'core/preference-storage.service.ts';
const LIBRARY_KNOWN_FILE = 'core/provide-klacks-common.ts';
const LIBRARY_STORAGE_KEY_TYPE = 'core/kc-storage-key.type.ts';
const LIBRARY_ENTRIES_NOT_RUN: readonly string[] = ['mcp'];
const LIBRARY_IMPORT = /(?:from\s+|import\s*\(\s*)['"]@klacks\/common\/([a-z-]+)/g;
const QUOTED_KEY = /'([^']+)'/g;
const ALLOWED_STORAGE_KEYS: readonly string[] = ['distill.notesSeenUntilUtc', 'distill.audio-input-device', 'distill.audio-input-label', 'distill.speech-pause-ms', 'distill.barge-in', 'distill.talk-mode', 'distill.assistant-bar-offset', 'distill.assistant-bar-collapsed', 'distill.greetingVariant'];
const KEYS_OF_EARLIER_VERSIONS: readonly string[] = ['distill.language', 'distill.theme', 'distill.expandedExplanations'];

const FORBIDDEN: readonly { name: string; pattern: RegExp }[] = [
  { name: 'Authorization header', pattern: /['"`]Authorization['"`]\s*[:,)]|\bAuthorization\s*:/ },
  { name: 'Bearer scheme', pattern: /['"`]Bearer\s/ },
  { name: 'token name', pattern: /\b(?:access|refresh|id|auth|session|bearer)[_-]?token\b/i },
  { name: 'sessionStorage', pattern: /\bsessionStorage\b/ },
  { name: 'IndexedDB', pattern: /\bindexedDB\b/ },
  { name: 'document.cookie', pattern: /\bdocument\s*\.\s*cookie\b/ },
];
const MASTODON_FILE = /mastodon/i;
const TOKEN_NAME = 'token name';
const LOCAL_STORAGE = /\blocalStorage\b/;

const toPosix = (value: string): string => value.split('\\').join('/');
const isProductionTypeScript = (path: string): boolean =>
  path.endsWith('.ts') && !path.endsWith('.spec.ts') && !path.endsWith('.testing.ts') && !path.endsWith('.d.ts') &&
  !toPosix(path).includes('/testing/');

function findForbidden(source: string, path = ''): string[] {
  return FORBIDDEN.filter(({ name, pattern }) => !(name === TOKEN_NAME && MASTODON_FILE.test(path)) && pattern.test(source)).map(({ name }) => name);
}

describe('cookie-only session', () => {
  const files = collectFiles(join(UI_ROOT, 'src'), isProductionTypeScript, BUILD_OUTPUT_FOLDERS).map((file) => ({
    path: toPosix(relative(UI_ROOT, file)),
    source: readFileSync(file, 'utf8'),
  }));

  describe('rule', () => {
    it('flags a bearer header, token names, session storage, IndexedDB and document.cookie', () => {
      expect(findForbidden('headers: { Authorization: `Bearer ${t}` }')).toEqual(['Authorization header', 'Bearer scheme']);
      expect(findForbidden("headers.set('Authorization', v)")).toEqual(['Authorization header']);
      expect(findForbidden('const accessToken = x;')).toEqual(['token name']);
      expect(findForbidden("store('refresh_token', v)")).toEqual(['token name']);
      expect(findForbidden('sessionStorage.setItem(k, v)')).toEqual(['sessionStorage']);
      expect(findForbidden('window.indexedDB.open(n)')).toEqual(['IndexedDB']);
      expect(findForbidden('const c = document.cookie;')).toEqual(['document.cookie']);
    });

    it('does not flag the session service, the request header or the device user code', () => {
      expect(findForbidden('this.session.markSignedOut();')).toEqual([]);
      expect(findForbidden("headers: { 'X-Distill-Request': '1' }")).toEqual([]);
      expect(findForbidden("readonly userCode = signal('');")).toEqual([]);
    });

    it('lets only a Mastodon file name the access token of a Mastodon instance (the field of its API), nothing else', () => {
      expect(findForbidden('const body = { accessToken: key };', 'src/app/infrastructure/api/data-mastodon-accounts.service.ts')).toEqual([]);
      expect(findForbidden('const body = { accessToken: key };', 'src/app/application/session/session.service.ts')).toEqual(['token name']);
      expect(findForbidden("headers.set('Authorization', v)", 'src/app/application/mastodon/mastodon.service.ts')).toEqual(['Authorization header']);
      expect(findForbidden('sessionStorage.setItem(k, v)', 'src/app/application/mastodon/mastodon.service.ts')).toEqual(['sessionStorage']);
    });
  });

  it('scans the app', () => {
    expect(files.map((file) => file.path)).toContain(KNOWN_FILE);
  });

  it('never sets an Authorization header, names a token or touches other browser storage', () => {
    const offenders = files
      .map((file) => ({ path: file.path, found: findForbidden(file.source, file.path) }))
      .filter((file) => file.found.length > 0)
      .map((file) => `${file.path}: ${file.found.join(', ')}`);
    expect(offenders).toEqual([]);
  });

  it('uses localStorage only in the preference store', () => {
    const offenders = files
      .filter((file) => file.path !== PREFERENCE_STORE && LOCAL_STORAGE.test(file.source))
      .map((file) => file.path);
    expect(offenders).toEqual([]);
  });

  describe('the Klacks.Common library the app runs', () => {
    const libraryFiles = collectFiles(LIBRARY_ROOT, isProductionTypeScript, BUILD_OUTPUT_FOLDERS)
      .map((file) => ({
        path: toPosix(relative(LIBRARY_ROOT, file)),
        source: readFileSync(file, 'utf8'),
      }))
      .filter((file) => !LIBRARY_ENTRIES_NOT_RUN.includes(file.path.split('/')[0]));

    it('is scanned', () => {
      expect(libraryFiles.map((file) => file.path)).toContain(LIBRARY_KNOWN_FILE);
    });

    it('leaves out only entries no Distill source imports', () => {
      const imported = files.flatMap((file) => [...file.source.matchAll(LIBRARY_IMPORT)].map((match) => match[1]));
      expect(imported.length).toBeGreaterThan(0);
      expect(imported.filter((entry) => LIBRARY_ENTRIES_NOT_RUN.includes(entry))).toEqual([]);
    });

    it('runs no code of a left-out entry through another library entry (only its translation files)', () => {
      const codeImports = libraryFiles.filter((file) =>
        LIBRARY_ENTRIES_NOT_RUN.some((entry) => new RegExp(`['"][./]*${entry}/(?!i18n/)`).test(file.source)),
      );
      expect(codeImports.map((file) => file.path)).toEqual([]);
    });

    it('never sets an Authorization header, names a token or touches other browser storage', () => {
      const offenders = libraryFiles
        .map((file) => ({ path: file.path, found: findForbidden(file.source, file.path) }))
        .filter((file) => file.found.length > 0)
        .map((file) => `${file.path}: ${file.found.join(', ')}`);
      expect(offenders).toEqual([]);
    });

    it('uses localStorage only in its preference store', () => {
      expect(libraryFiles.filter((file) => file.path !== LIBRARY_PREFERENCE_STORE && LOCAL_STORAGE.test(file.source)).map((file) => file.path)).toEqual([]);
    });
  });

  it('stores only the listed keys in its own store', () => {
    expect(Object.values(StorageKeys).sort()).toEqual([...ALLOWED_STORAGE_KEYS].sort());
  });

  it('leaves the keys of the language, the theme and the open explanations to the library, under its prefix: one owner each', () => {
    expect(KEYS_OF_EARLIER_VERSIONS.every((key) => key.startsWith(DISTILL_STORAGE_PREFIX))).toBe(true);
    expect(KEYS_OF_EARLIER_VERSIONS.filter((key) => (Object.values(StorageKeys) as string[]).includes(key))).toEqual([]);
  });

  it('gives every key the library can store exactly one owner under the prefix, the library or Distill', () => {
    const source = readFileSync(join(LIBRARY_ROOT, LIBRARY_STORAGE_KEY_TYPE), 'utf8');
    const libraryKeys = [...source.matchAll(QUOTED_KEY)].map((match) => DISTILL_STORAGE_PREFIX + match[1]);
    const distillKeys = Object.values(StorageKeys) as string[];

    expect(libraryKeys.length).toBeGreaterThan(KEYS_OF_EARLIER_VERSIONS.length);
    expect(libraryKeys.filter((key) => Number(KEYS_OF_EARLIER_VERSIONS.includes(key)) + Number(distillKeys.includes(key)) !== 1)).toEqual([]);
  });
});
