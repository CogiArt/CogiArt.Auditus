// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard: Distill keeps no copy of the hold-to-talk of the space bar. The shared bar's field directive (kcBarField) holds the key logic;
 * a file under src/app must neither name the old directive (appHoldToTalk, HoldToTalkDirective), nor be called hold-to-talk, nor define a
 * directive that reads the space bar to talk.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const THIS_GUARD = 'src/app/no-local-hold-to-talk.guard.spec.ts';
const KNOWN_FILE = 'src/app/app.config.ts';
const OLD_DIRECTIVE = /\bappHoldToTalk\b|\bHoldToTalkDirective\b/;
const HOLD_TO_TALK_FILE_NAME = /hold-to-talk/i;
const DIRECTIVE = /@Directive\s*\(/;
const SPACE_KEY = /TalkKey\.KEY|key\s*===?\s*(?:' '|" ")|code\s*===?\s*(?:'Space'|"Space")/;
const TALKING = /talk/i;
const RULE =
  'The hold-to-talk of the space bar is the library\'s (kcBarField with [kcBarTalk] on the field of the bar). Do not copy it back into Distill.';

const toPosix = (value: string): string => value.split('\\').join('/');
const isDirectiveReadingSpaceToTalk = (text: string): boolean => DIRECTIVE.test(text) && SPACE_KEY.test(text) && TALKING.test(text);

describe('Distill keeps no copy of the hold-to-talk', () => {
  const files = collectFiles(join(UI_ROOT, 'src', 'app'), (path) => path.endsWith('.ts') || path.endsWith('.html'), BUILD_OUTPUT_FOLDERS)
    .map((path) => toPosix(relative(UI_ROOT, path)))
    .filter((file) => file !== THIS_GUARD);
  const source = (file: string): string => readFileSync(join(UI_ROOT, file), 'utf8');

  it('scans the application sources', () => {
    expect(files).toContain(KNOWN_FILE);
  });

  it('names the old directive nowhere', () => {
    expect(files.filter((file) => OLD_DIRECTIVE.test(source(file))), RULE).toEqual([]);
  });

  it('has no file called hold-to-talk', () => {
    expect(files.filter((file) => HOLD_TO_TALK_FILE_NAME.test(file.split('/').at(-1) ?? '')), RULE).toEqual([]);
  });

  it('defines no directive that reads the space bar to talk', () => {
    expect(files.filter((file) => isDirectiveReadingSpaceToTalk(source(file))), RULE).toEqual([]);
  });

  it('recognises what it guards against', () => {
    expect(OLD_DIRECTIVE.test('<input appHoldToTalk />')).toBe(true);
    expect(OLD_DIRECTIVE.test('export class HoldToTalkDirective {}')).toBe(true);
    expect(isDirectiveReadingSpaceToTalk("@Directive({}) class A { onKey(e) { if (e.key === ' ') this.talkStart.emit(); } }")).toBe(true);
    expect(isDirectiveReadingSpaceToTalk("@Directive({}) class A { onKey(e) { if (e.key === ' ') this.toggle(); } }")).toBe(false);
    expect(isDirectiveReadingSpaceToTalk("class A { onKey(e) { if (e.key === ' ') this.talk(); } }")).toBe(false);
    expect(isDirectiveReadingSpaceToTalk('@Directive({}) class A { onKey(e) { if (e.key === " ") this.talkStart.emit(); } }')).toBe(true);
    expect(isDirectiveReadingSpaceToTalk('@Directive({}) class A { onKey(e) { if (e.code === "Space") this.talkStart.emit(); } }')).toBe(true);
  });
});
