// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the cookie-only session: the session lives in the HttpOnly cookie of the API. Production code never sets an
 * Authorization header, never names a token, never touches sessionStorage, IndexedDB or document.cookie, and uses
 * localStorage only in the preference store, whose four keys are the "seen until" timestamp of the dashboard, the offset of the
 * assistant bar, whether it is folded, and the number of the opening of the start greeting used last. The language, the theme, the ids of
 * the opened explanations and the speech settings of this browser (the chosen microphone and its name, the speech pause, the switch for
 * speech interruption, the talk mode, the notice about the conversation mode) are kept by the CogiArt.Common library in its own store under Auditus' prefix, so they keep the keys of earlier versions (the newest one has no earlier version); so is signed-out-by-person (one fixed word: the person signed out on
 * a page), which Auditus never writes; every key the
 * library can store (its type KcStorageKey) has exactly one owner under that prefix, the library or Auditus. The library's UI sources (common/CogiArt.Common) are scanned by the same rules, with its preference store as the only
 * localStorage user. One library file is exempt from the header rules (LIBRARY_COPY_TEXT_FILE): the connection examples of the MCP
 * token card, a text the owner copies into an outside tool ("Authorization: Bearer <TOKEN>" with a placeholder); it sends nothing.
 * The reload after an update may keep its own marks (address and time of an attempt) in the session storage, and the sign-in at another
 * app the page wanted before it (a path of the app itself, LIBRARY_WANTED_PAGE_FILE). A page that loads a new version by itself keeps
 * the paths of the main scripts it already tried, so a server never makes it loop (LIBRARY_PAGE_UPDATE_FILE): no data of the owner.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { AUDITUS_STORAGE_PREFIX } from './domain/constants/cogiart-common.constants';
import { StorageKeys } from './domain/constants/storage-keys.constants';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const KNOWN_FILE = 'src/app/app.config.ts';
const PREFERENCE_STORE = 'src/app/infrastructure/storage/preference-storage.service.ts';
const LIBRARY_ROOT = resolve(UI_ROOT, '..', 'common', 'CogiArt.Common', 'CogiArt.Common.Ui', 'src');
const LIBRARY_PREFERENCE_STORE = 'core/preference-storage.service.ts';
const LIBRARY_KNOWN_FILE = 'core/provide-cogiart-common.ts';
const LIBRARY_STORAGE_KEY_TYPE = 'core/kc-storage-key.type.ts';
const LIBRARY_COPY_TEXT_FILE = 'mcp/shared/mcp-connection-snippets.helper.ts';
const LIBRARY_RELOAD_MARKS_FILE = 'reload/kc-reload-after-update.service.ts';
const RELOAD_MARKS_ACCESS = /sessionStorage\.(getItem|setItem)\(KC_RELOAD_MARKS_KEY\b/g;
const LIBRARY_WANTED_PAGE_FILE = 'house-return/kc-house-wanted-page.helper.ts';
const WANTED_PAGE_ACCESS = /sessionStorage\.(getItem|setItem|removeItem)\(WANTED_KEY\b/g;
const WANTED_PAGE_CALLS: readonly string[] = ['getItem', 'removeItem', 'setItem'];
// Script paths already tried by the reload for a new version, kept against a reload loop.
const LIBRARY_PAGE_UPDATE_FILE = 'core/page-update/kc-page-update.service.ts';
const PAGE_UPDATE_ACCESS = /sessionStorage\.(getItem|setItem)\(KC_PAGE_UPDATE_TRIED_KEY\b/g;
const LIBRARY_FILES_WITH_OWN_TEST: readonly string[] = [LIBRARY_COPY_TEXT_FILE, LIBRARY_RELOAD_MARKS_FILE, LIBRARY_WANTED_PAGE_FILE, LIBRARY_PAGE_UPDATE_FILE];
const SENDS_SOMETHING = /\bHttpClient\b|\bfetch\s*\(|\bXMLHttpRequest\b|\bWebSocket\b|\bEventSource\b/;
const QUOTED_KEY = /'([^']+)'/g;
const ALLOWED_STORAGE_KEYS: readonly string[] = ['auditus.notesSeenUntilUtc', 'auditus.assistant-bar-offset', 'auditus.assistant-bar-collapsed', 'auditus.greetingVariant'];
const LIBRARY_KEYS: readonly string[] = ['auditus.language', 'auditus.theme', 'auditus.expandedExplanations', 'auditus.audio-input-device', 'auditus.audio-input-label', 'auditus.speech-pause-ms', 'auditus.barge-in', 'auditus.talk-mode', 'auditus.conversation-notice', 'auditus.signed-out-by-person'];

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
      expect(findForbidden("headers: { 'X-Auditus-Request': '1' }")).toEqual([]);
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

  describe('the CogiArt.Common library the app runs', () => {
    const libraryFiles = collectFiles(LIBRARY_ROOT, isProductionTypeScript, BUILD_OUTPUT_FOLDERS)
      .map((file) => ({
        path: toPosix(relative(LIBRARY_ROOT, file)),
        source: readFileSync(file, 'utf8'),
      }))
      .filter((file) => !LIBRARY_FILES_WITH_OWN_TEST.includes(file.path));

    it('is scanned', () => {
      expect(libraryFiles.map((file) => file.path)).toContain(LIBRARY_KNOWN_FILE);
    });

    it('exempts only the copy text of the MCP connection examples, which holds a placeholder and sends nothing', () => {
      const copyText = readFileSync(join(LIBRARY_ROOT, LIBRARY_COPY_TEXT_FILE), 'utf8');
      expect(copyText).toContain('MCP_TOKEN_PLACEHOLDER');
      expect(SENDS_SOMETHING.test(copyText)).toBe(false);
      expect(findForbidden(copyText.replaceAll(/Authorization:? `?"?Bearer \$\{MCP_TOKEN_PLACEHOLDER\}/g, ''), LIBRARY_COPY_TEXT_FILE)).toEqual([]);
    });

    it('exempts the reload after an update only for its own marks (addresses and times) in the session storage', () => {
      const marks = readFileSync(join(LIBRARY_ROOT, LIBRARY_RELOAD_MARKS_FILE), 'utf8');
      expect(marks.match(RELOAD_MARKS_ACCESS)?.length).toBe(2);
      expect(findForbidden(marks.replaceAll(RELOAD_MARKS_ACCESS, ''), LIBRARY_RELOAD_MARKS_FILE)).toEqual([]);
    });

    it('exempts the page wanted before a sign-in only for its own key in the session storage: one write, one read, one removal', () => {
      const wanted = readFileSync(join(LIBRARY_ROOT, LIBRARY_WANTED_PAGE_FILE), 'utf8');
      expect([...wanted.matchAll(WANTED_PAGE_ACCESS)].map((match) => match[1]).sort()).toEqual([...WANTED_PAGE_CALLS]);
      expect(findForbidden(wanted.replaceAll(WANTED_PAGE_ACCESS, ''), LIBRARY_WANTED_PAGE_FILE)).toEqual([]);
      expect(LOCAL_STORAGE.test(wanted)).toBe(false);
    });

    it('exempts the reload for a new version only for the tried script paths in the session storage: one read, one write', () => {
      const update = readFileSync(join(LIBRARY_ROOT, LIBRARY_PAGE_UPDATE_FILE), 'utf8');
      expect([...update.matchAll(PAGE_UPDATE_ACCESS)].map((match) => match[1])).toEqual(['getItem', 'setItem']);
      expect(update).toContain("sessionStorage.setItem(KC_PAGE_UPDATE_TRIED_KEY, [...tried, found].join('\\n'))");
      expect(update).toContain('this.reload(view, found.pathname)');
      expect(findForbidden(update.replaceAll(PAGE_UPDATE_ACCESS, ''), LIBRARY_PAGE_UPDATE_FILE)).toEqual([]);
      expect(LOCAL_STORAGE.test(update)).toBe(false);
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

  it('leaves the keys of the language, the theme, the open explanations, the speech settings and the conversation notice to the library, under its prefix: one owner each', () => {
    expect(LIBRARY_KEYS.every((key) => key.startsWith(AUDITUS_STORAGE_PREFIX))).toBe(true);
    expect(LIBRARY_KEYS.filter((key) => (Object.values(StorageKeys) as string[]).includes(key))).toEqual([]);
  });

  it('gives every key the library can store exactly one owner under the prefix, the library or Auditus', () => {
    const source = readFileSync(join(LIBRARY_ROOT, LIBRARY_STORAGE_KEY_TYPE), 'utf8');
    const libraryKeys = [...source.matchAll(QUOTED_KEY)].map((match) => AUDITUS_STORAGE_PREFIX + match[1]);
    const auditusKeys = Object.values(StorageKeys) as string[];

    expect(libraryKeys.length).toBeGreaterThan(0);
    expect(libraryKeys.filter((key) => Number(LIBRARY_KEYS.includes(key)) + Number(auditusKeys.includes(key)) !== 1)).toEqual([]);
  });
});
