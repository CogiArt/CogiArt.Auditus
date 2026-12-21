// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readdirSync, readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const LIBRARY_SPEECH = resolve(APP_ROOT, '..', '..', '..', 'common', 'CogiArt.Common', 'CogiArt.Common.Ui', 'src', 'speech');
const TEMPLATE_EXTENSION = '.html';
const COMPONENT_EXTENSION = '.component.ts';
const SPEC_SUFFIX = '.spec.ts';
const INLINE_TEMPLATE = /template:\s*(`[^`]*`|'[^']*'|"[^"]*")/g;
const FORBIDDEN: readonly (readonly [string, RegExp])[] = [
  ['an address field', /type\s*=\s*["']url["']/i],
  ['a password or key field', /type\s*=\s*["']password["']|<app-password-input\b/i],
  ['an address or key id', /id\s*=\s*["'][^"']*(?:address|url|key)[^"']*["']/i],
  ['a form with a save button', /<form\b|type\s*=\s*["']submit["']/i],
];
const RULE =
  'The speech cards never ask for the address of Klacks.Stt or a key: Auditus knows the address itself (the start script hands ' +
  'it to the API) and every change saves itself, so there is no form and no save button.';

interface Template {
  readonly name: string;
  readonly markup: string;
}

function filesOf(folder: string): string[] {
  return readdirSync(folder, { withFileTypes: true }).flatMap((entry) => {
    const path = join(folder, entry.name);
    return entry.isDirectory() ? filesOf(path) : [path];
  });
}

function templatesOf(path: string): Template[] {
  const name = relative(LIBRARY_SPEECH, path).replace(/\\/g, '/');
  const source = readFileSync(path, 'utf8');
  if (path.endsWith(TEMPLATE_EXTENSION)) {
    return [{ name, markup: source }];
  }
  if (path.endsWith(COMPONENT_EXTENSION) && !path.endsWith(SPEC_SUFFIX)) {
    return [...source.matchAll(INLINE_TEMPLATE)].map((match) => ({ name: name + ' (inline template)', markup: match[1] }));
  }
  return [];
}

describe('the speech cards of CogiArt.Common ask for no address and no key', () => {
  const templates = filesOf(LIBRARY_SPEECH).flatMap(templatesOf);
  const names = templates.map((template) => template.name);

  it('scans the speech settings card, the voice card, the name list and the microphone test', () => {
    expect(names).toEqual(
      expect.arrayContaining([
        'settings/speech-settings-card.component.html',
        'voice/speech-voice-card.component.html',
        'glossary/speech-glossary-card.component.html',
        'microphone/speech-microphone-test-card.component.html',
      ]),
    );
  });

  it('scans the inline template of a component too', () => {
    expect(names).toContain('input/kc-speech-local-unreachable-hint.component.ts (inline template)');
  });

  it.each(FORBIDDEN)('no template has %s', (_name, pattern) => {
    const offenders = templates.filter((template) => pattern.test(template.markup)).map((template) => template.name);

    expect({ offenders, rule: RULE }).toEqual({ offenders: [], rule: RULE });
  });
});
