// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the language files of the four core languages in src/assets/i18n: one file per core language and no other,
 * the keys of German in every file, sorted keys, no empty text, the placeholders of English in every language, German
 * without "ß" and without the formal address, French without the familiar address, and every key written in the code exists. Keys are always written out in
 * full in code (never built from pieces), so this scan sees all of them. The CogiArt.Common library merges its own texts under Auditus'
 * (Auditus' text wins): every language file holds the texts the library asks the app to word (missingAppKeys of the appearance card,
 * MCP_REQUIRED_APP_KEYS of the MCP token card, SPEECH_REQUIRED_APP_KEYS of the four speech cards),
 * and Auditus words every text of the library's theme and appearance areas itself, so the profile page keeps Auditus' wording;
 * the shared bar keeps its own name (bar.label is not overridden) and Auditus words only the name of the bar's role (assistant.bar.role-name).
 */
import { APPEARANCE_REQUIRED_APP_KEYS, missingAppKeys } from '@cogiart/common/appearance';
import { missingRequiredAppKeys } from '@cogiart/common/core';
import { MCP_REQUIRED_APP_KEYS } from '@cogiart/common/mcp';
import { SPEECH_REQUIRED_APP_KEYS } from '@cogiart/common/speech';
import { readdirSync, readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { CORE_LANGUAGES } from './domain/constants/ui-languages.constants';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const I18N_FOLDER = join(UI_ROOT, 'src', 'assets', 'i18n');
const LIBRARY_UI_SOURCE = resolve(UI_ROOT, '..', 'common', 'CogiArt.Common', 'CogiArt.Common.Ui', 'src');
const LIBRARY_AREAS_AUDITUS_WORDS: readonly string[] = ['theme', 'appearance'];
const JSON_EXTENSION = '.json';
const BAR_NAME_KEY = 'bar.label';
const BAR_ROLE_NAME_KEY = 'assistant.bar.role-name';
const APP_NAME = 'Auditus';
const ASSISTANT_NAME = 'Dodi';
const KNOWN_FILE = 'src/app/app.config.ts';
const KEY_PREFIXES: readonly string[] = [
  'app', 'common', 'errors', 'footer', 'header', 'language', 'nav', 'pagination', 'password-input',
  'setup', 'setup-playbook', 'login', 'change-password', 'notes', 'note-kind', 'mailboxes', 'mailbox-add', 'device-code',
  'mailbox-password', 'mailbox-connection', 'mail-provider', 'connection-test', 'last-error', 'messages', 'ai-settings', 'run', 'counters', 'search', 'theme', 'profile',
  'slack-token', 'slack-add', 'mastodon-token', 'mastodon-add', 'hacker-news-add', 'discourse-add', 'misskey-add', 'processing-mode', 'account-kind', 'chat-context', 'dashboard', 'telegram-sign-in', 'settings', 'speech', 'assistant', 'notifications', 'licence', 'imprint', 'privacy', 'linked-device', 'mcp', 'mcp-settings', 'channel-setup', 'vault', 'channel-plugins',
];
const PLACEHOLDER = /\{\{\s*([A-Za-z0-9_]+)\s*\}\}/g;
const QUOTED = /(['"`])([a-z][a-z0-9-]*(?:\.[a-z0-9-]+)+)\1/g;
const FAMILIAR_FRENCH_PRONOUN = /(?:^|[^\p{L}])(?:tu|toi|ton|ta|tes|te|t['’])(?![\p{L}])|-(?:toi|tu)(?![\p{L}])/iu;
const FAMILIAR_FRENCH_IMPERATIVE = /(?:^|[.!?:;] |« )(?:Réessaie|Choisis|Pose|Repose|Attends|Réponds|Écris|Augmente|Parle)(?![\p{L}])/u;
const isFamiliarFrench = (text: string): boolean => FAMILIAR_FRENCH_PRONOUN.test(text) || FAMILIAR_FRENCH_IMPERATIVE.test(text);
const FORMAL_ADDRESS = /\b(?:Sie|Ihnen|Ihr|Ihre|Ihren|Ihrem|Ihrer|Ihres)\b/;
const LANGUAGES: string[] = [...CORE_LANGUAGES];

type Catalogue = Record<string, unknown>;

const toPosix = (value: string): string => value.split('\\').join('/');
const load = (language: string): Catalogue =>
  JSON.parse(readFileSync(join(I18N_FOLDER, `${language}${JSON_EXTENSION}`), 'utf8')) as Catalogue;
const placeholders = (text: string): string[] => [...text.matchAll(PLACEHOLDER)].map((match) => match[1]).sort();

export function keysInSource(source: string): string[] {
  return [...source.matchAll(QUOTED)]
    .map((match) => match[2])
    .filter((key) => KEY_PREFIXES.includes(key.split('.')[0]));
}

describe('i18n catalogue', () => {
  const catalogues = new Map<string, Catalogue>(LANGUAGES.map((language) => [language, load(language)]));
  const catalogue = (language: string): Catalogue => catalogues.get(language) ?? {};
  const de = catalogue('de');
  const en = catalogue('en');

  describe('rule', () => {
    it('finds full keys with a known prefix in templates and code, not file names or other dotted strings', () => {
      expect(keysInSource(`{{ 'notes.title' | translate }} this.translate.instant("errors.generic")`)).toEqual([
        'notes.title',
        'errors.generic',
      ]);
      expect(keysInSource(`import x from './a.service'; const url = 'api.example.com';`)).toEqual([]);
    });

    it('extracts placeholders and recognises the formal address', () => {
      expect(placeholders('Noch {{seconds}} s, Code {{ code }}')).toEqual(['code', 'seconds']);
      expect(FORMAL_ADDRESS.test('Bitte geben Sie das Passwort ein')).toBe(true);
      expect(FORMAL_ADDRESS.test('Gib dein Passwort ein')).toBe(false);
      expect(isFamiliarFrench('Pose une question sur tes notes')).toBe(true);
      expect(isFamiliarFrench('Reconnecte-toi. Réessaie.')).toBe(true);
      expect(isFamiliarFrench('Posez une question sur vos notes. Réessayez.')).toBe(false);
      expect(isFamiliarFrench("La prochaine relève réessaie d'elle-même.")).toBe(false);
      expect(isFamiliarFrench('Le menu est ici : votre compte, le voyage, la tonalité')).toBe(false);
    });
  });

  it('has one file per core language and no other file', () => {
    expect(readdirSync(I18N_FOLDER).sort()).toEqual(LANGUAGES.map((language) => `${language}${JSON_EXTENSION}`).sort());
  });

  it.each(LANGUAGES)('has the keys of German in %s', (language) => {
    expect(Object.keys(catalogue(language)).sort()).toEqual(Object.keys(de).sort());
  });

  it.each(LANGUAGES)('keeps the keys of %s sorted, so a diff stays readable', (language) => {
    const keys = Object.keys(catalogue(language));
    expect(keys).toEqual([...keys].sort());
  });

  it.each(LANGUAGES)('has a non-empty text for every key in %s and the placeholders of English', (language) => {
    const texts = catalogue(language);
    const problems = Object.keys(en).flatMap((key) => {
      const english = en[key];
      const text = texts[key];
      if (typeof english !== 'string' || typeof text !== 'string' || english.trim() === '' || text.trim() === '') {
        return [`${key}: empty or not a text`];
      }
      return placeholders(english).join() === placeholders(text).join() ? [] : [`${key}: placeholders differ`];
    });
    expect(problems).toEqual([]);
  });

  it('writes German in Swiss spelling and with du', () => {
    const problems = Object.entries(de)
      .filter(([, text]) => typeof text === 'string' && (text.includes('ß') || FORMAL_ADDRESS.test(text)))
      .map(([key]) => key);
    expect(problems).toEqual([]);
  });

  it('writes French with vous: no tu, te, ton, ta, tes, toi and no familiar imperative', () => {
    const problems = Object.entries(catalogue('fr'))
      .filter(([, text]) => typeof text === 'string' && isFamiliarFrench(text))
      .map(([key]) => key);
    expect(problems).toEqual([]);
  });

  it.each(LANGUAGES)('words in %s every text the library asks the app to word', (language) => {
    expect(APPEARANCE_REQUIRED_APP_KEYS.length).toBeGreaterThan(0);
    expect(missingAppKeys(catalogue(language) as Record<string, string>)).toEqual([]);
    expect(missingRequiredAppKeys(catalogue(language) as Record<string, string>, MCP_REQUIRED_APP_KEYS)).toEqual([]);
    expect(SPEECH_REQUIRED_APP_KEYS.length).toBeGreaterThan(0);
    expect(missingRequiredAppKeys(catalogue(language) as Record<string, string>, SPEECH_REQUIRED_APP_KEYS)).toEqual([]);
  });

  it.each(LANGUAGES)('leaves the name of the shared bar (bar.label) to the library in %s and names the role of the bar after the app', (language) => {
    const library = JSON.parse(readFileSync(join(LIBRARY_UI_SOURCE, 'bar', 'i18n', `${language}${JSON_EXTENSION}`), 'utf8')) as Catalogue;
    expect(typeof library[BAR_NAME_KEY]).toBe('string');
    expect(catalogue(language)).not.toHaveProperty(BAR_NAME_KEY);
    expect(catalogue(language)[BAR_ROLE_NAME_KEY]).toBe(APP_NAME);
    expect(catalogue(language)[BAR_ROLE_NAME_KEY]).not.toContain(ASSISTANT_NAME);
  });

  it.each(LANGUAGES)("words in %s every text of the library's theme and appearance areas itself", (language) => {
    const missing = LIBRARY_AREAS_AUDITUS_WORDS.flatMap((area) => {
      const library = JSON.parse(readFileSync(join(LIBRARY_UI_SOURCE, area, 'i18n', `${language}${JSON_EXTENSION}`), 'utf8')) as Catalogue;
      return Object.keys(library).filter((key) => !(key in catalogue(language))).map((key) => `${area}: ${key}`);
    });
    expect(missing).toEqual([]);
  });

  it('knows every key the code uses', () => {
    const files = collectFiles(
      join(UI_ROOT, 'src', 'app'),
      (path) => (path.endsWith('.ts') || path.endsWith('.html')) && !path.endsWith('.spec.ts'),
      BUILD_OUTPUT_FOLDERS,
    );
    expect(files.map((file) => toPosix(relative(UI_ROOT, file)))).toContain(KNOWN_FILE);
    const missing = files.flatMap((file) =>
      keysInSource(readFileSync(file, 'utf8'))
        .filter((key) => !(key in en))
        .map((key) => `${toPosix(relative(UI_ROOT, file))}: ${key}`),
    );
    expect(missing).toEqual([]);
  });
});
