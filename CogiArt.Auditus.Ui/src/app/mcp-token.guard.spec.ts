// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the one-time token of an external AI tool: the API shows it once, in the answer to creating it, and only the token card of
 * CogiArt.Common holds it (the library's own guard keeps it there). Auditus' production code takes from the library's MCP area only
 * the card and the public address token, so no Auditus file can read, keep or pass on a created token; no Auditus file names the
 * field of the old key answer any more; and no file about the access for external AI tools touches browser storage, the history or
 * the address.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const KNOWN_FILE = 'src/app/app.config.ts';
const CARD_FILE = 'src/app/presentation/workplace/mcp/mcp-settings-card.component.ts';
const ALLOWED_LIBRARY_NAMES: readonly string[] = ['KcMcpTokenCardComponent', 'KC_MCP_PUBLIC_BASE_URL'];
const LIBRARY_IMPORT = /import\s*\{([^}]*)\}\s*from\s*['"]@cogiart\/common\/mcp['"]/g;
const OLD_KEY_FIELD = /\bplainKey\b|\bMcpKeyCreated\b|\bMcpKeyCreateResult\b/;
const MCP_FILE = /(?:^|\/)(?:mcp|data-mcp|create-mcp)(?:[-./]|$)|\/mcp\/|mcp-[a-z-]+\.(?:ts|html|scss)$/;
const BROWSER_MEMORY: readonly { name: string; pattern: RegExp }[] = [
  { name: 'localStorage', pattern: /\blocalStorage\b/ },
  { name: 'sessionStorage', pattern: /\bsessionStorage\b/ },
  { name: 'StorageKeys', pattern: /\bStorageKeys\b/ },
  { name: 'indexedDB', pattern: /\bindexedDB\b/ },
  { name: 'document.cookie', pattern: /\bdocument\s*\.\s*cookie\b/ },
  { name: 'history', pattern: /\bhistory\s*\.\s*(?:state|pushState|replaceState)\b/ },
  { name: 'location', pattern: /\b(?:window\s*\.\s*)?location\s*\.\s*(?:href|hash|search|assign|replace)\b/ },
];

const toPosix = (value: string): string => value.split('\\').join('/');
const isProduction = (path: string): boolean =>
  (path.endsWith('.ts') || path.endsWith('.html')) &&
  !path.endsWith('.spec.ts') &&
  !path.endsWith('.testing.ts') &&
  !path.endsWith('.d.ts') &&
  !toPosix(path).includes('/testing/');

export const libraryMcpNamesIn = (source: string): string[] =>
  [...source.matchAll(LIBRARY_IMPORT)].flatMap((match) =>
    match[1]
      .split(',')
      .map((name) => name.trim().split(/\s+as\s+/)[0])
      .filter((name) => name !== ''),
  );
export const isMcpFile = (path: string): boolean => MCP_FILE.test(toPosix(path));
export const browserMemoryIn = (source: string): string[] => BROWSER_MEMORY.filter(({ pattern }) => pattern.test(source)).map(({ name }) => name);

describe('the one-time token of an external AI tool', () => {
  const files = collectFiles(join(UI_ROOT, 'src'), isProduction, BUILD_OUTPUT_FOLDERS).map((file) => ({
    path: toPosix(relative(UI_ROOT, file)),
    source: readFileSync(file, 'utf8'),
  }));

  describe('rule', () => {
    it('reads the names a file takes from the MCP area of the library', () => {
      expect(libraryMcpNamesIn("import { KcMcpTokenCardComponent } from '@cogiart/common/mcp';")).toEqual(['KcMcpTokenCardComponent']);
      expect(libraryMcpNamesIn("import {\n  McpTokenPageService as Page,\n  DataMcpService,\n} from '@cogiart/common/mcp';")).toEqual([
        'McpTokenPageService',
        'DataMcpService',
      ]);
      expect(libraryMcpNamesIn("import { DataMcpService } from './data-mcp.service';")).toEqual([]);
    });

    it('finds the files about the access for tools and the browser memory', () => {
      expect(isMcpFile('src/app/infrastructure/api/data-mcp.service.ts')).toBe(true);
      expect(isMcpFile('src/app/presentation/workplace/notes/notes.component.ts')).toBe(false);
      expect(browserMemoryIn('localStorage.setItem("k", key); history.pushState({ key }, "")')).toEqual(['localStorage', 'history']);
      expect(browserMemoryIn('const stored = this.page.settings();')).toEqual([]);
    });
  });

  it('scans the app', () => {
    expect(files.map((file) => file.path)).toContain(KNOWN_FILE);
    expect(files.filter((file) => isMcpFile(file.path)).length).toBeGreaterThan(0);
  });

  it('takes from the MCP area of the library only the token card and the public address', () => {
    const offenders = files
      .map((file) => ({ path: file.path, names: libraryMcpNamesIn(file.source).filter((name) => !ALLOWED_LIBRARY_NAMES.includes(name)) }))
      .filter((file) => file.names.length > 0)
      .map((file) => `${file.path}: ${file.names.join(', ')}`);

    expect(offenders).toEqual([]);
    expect([...libraryMcpNamesIn(files.find((file) => file.path === CARD_FILE)?.source ?? '')].sort()).toEqual(
      [...ALLOWED_LIBRARY_NAMES].sort(),
    );
  });

  it('names the created key of the old dialog nowhere', () => {
    expect(files.filter((file) => OLD_KEY_FIELD.test(file.source)).map((file) => file.path)).toEqual([]);
  });

  it('keeps every file about the access for tools away from browser storage, the history and the address', () => {
    const offenders = files
      .filter((file) => isMcpFile(file.path))
      .map((file) => ({ path: file.path, found: browserMemoryIn(file.source) }))
      .filter((file) => file.found.length > 0)
      .map((file) => `${file.path}: ${file.found.join(', ')}`);

    expect(offenders).toEqual([]);
  });
});
