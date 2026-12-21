// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard: a command symbol that carries a meaning across the app comes from the one vocabulary
 * (src/app/presentation/shared/icon-command/command-icons.constants.ts). Circling or turning arrows (FontAwesome rotate, sync, redo,
 * undo, repeat, history) and the symbols the vocabulary gives a meaning (magnifying glass, step back, cloud with an arrow down),
 * under any of their FontAwesome alias names, may be named only there, and the symbol of a pass (IconRefreshComponent) only there, in its own file and in the nav items. A template
 * that shows the symbol of a pass belongs to a component that takes it from the vocabulary. This is how "Jetzt abrufen" once
 * showed other arrows than the start on the page "Abruf", and how the same arrows meant reload, retry, restart and sync at once.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const SCANNED_ROOT = 'src';
const VOCABULARY = 'src/app/presentation/shared/icon-command/command-icons.constants.ts';
const THIS_GUARD = 'src/app/command-icons-vocabulary.guard.spec.ts';
const PASS_SYMBOL_OWNERS: readonly string[] = [
  VOCABULARY,
  THIS_GUARD,
  'src/app/presentation/icons/icon-refresh.component.ts',
  'src/app/presentation/icons/nav-icons.spec.ts',
  'src/app/presentation/surface/nav/nav-items.constants.ts',
];
const TYPESCRIPT_EXTENSION = '.ts';
const TEMPLATE_EXTENSION = '.html';
const MEANING_ICON =
  /\bfa(?:\w*Rotate\w*|Sync\w*|Refresh|Redo\w*|Undo\w*|Repeat|History|ArrowsSpin|MagnifyingGlass|Search|BackwardStep|StepBackward|CloudArrowDown|CloudDownload\w*)\b/;
const PASS_SYMBOL = /\bIconRefreshComponent\b/;
const PASS_SYMBOL_TAG = /<app-icon-refresh\b/;
const VOCABULARY_PASS_SYMBOL = 'COMMAND_ICON_COMPONENTS.fetchNow';
const RULE =
  'Command symbols with a meaning (start a pass, look up, restart, update a list, undo) come from ' +
  'src/app/presentation/shared/icon-command/command-icons.constants.ts: refer to COMMAND_ICONS or COMMAND_ICON_COMPONENTS, never to the ' +
  'FontAwesome icon or to IconRefreshComponent directly. Circling arrows mean "start a pass" and nothing else.';

const toPosix = (value: string): string => value.split('\\').join('/');

const collect = (extension: string): string[] =>
  collectFiles(join(UI_ROOT, SCANNED_ROOT), (path) => path.endsWith(extension), BUILD_OUTPUT_FOLDERS).map((path) =>
    toPosix(relative(UI_ROOT, path)),
  );

describe('command symbols with a meaning come from the one vocabulary', () => {
  const sources = collect(TYPESCRIPT_EXTENSION);
  const templates = collect(TEMPLATE_EXTENSION);
  const source = (file: string): string => readFileSync(join(UI_ROOT, file), 'utf8');
  const componentOf = (template: string): string => template.slice(0, -TEMPLATE_EXTENSION.length) + TYPESCRIPT_EXTENSION;

  it('scans the vocabulary, which holds the symbols', () => {
    expect(sources).toContain(VOCABULARY);
    expect(MEANING_ICON.test(source(VOCABULARY))).toBe(true);
    expect(PASS_SYMBOL.test(source(VOCABULARY))).toBe(true);
  });

  it('names a turning arrow or another symbol with a meaning nowhere but in the vocabulary', () => {
    const offenders = sources.filter((file) => file !== VOCABULARY && file !== THIS_GUARD && MEANING_ICON.test(source(file)));

    expect(offenders, RULE).toEqual([]);
  });

  it('names the symbol of a pass only in the vocabulary, its own file and the nav items', () => {
    const offenders = sources.filter((file) => !PASS_SYMBOL_OWNERS.includes(file) && PASS_SYMBOL.test(source(file)));

    expect(offenders, RULE).toEqual([]);
  });

  it('shows the symbol of a pass only in a component that takes it from the vocabulary', () => {
    const inlineOffenders = sources.filter(
      (file) => !PASS_SYMBOL_OWNERS.includes(file) && PASS_SYMBOL_TAG.test(source(file)) && !source(file).includes(VOCABULARY_PASS_SYMBOL),
    );
    const templateOffenders = templates.filter(
      (file) => PASS_SYMBOL_TAG.test(source(file)) && !source(componentOf(file)).includes(VOCABULARY_PASS_SYMBOL),
    );

    expect([...inlineOffenders, ...templateOffenders], RULE).toEqual([]);
  });

  it('recognises the symbols it guards against', () => {
    expect(MEANING_ICON.test("import { faRotateRight } from '@fortawesome/free-solid-svg-icons';")).toBe(true);
    expect(MEANING_ICON.test('refresh: faRotate,')).toBe(true);
    expect(MEANING_ICON.test('restart: faArrowsRotate,')).toBe(true);
    expect(MEANING_ICON.test('undo: faRotateLeft,')).toBe(true);
    expect(MEANING_ICON.test('sync: faSyncAlt,')).toBe(true);
    expect(MEANING_ICON.test('check: faMagnifyingGlass,')).toBe(true);
    expect(MEANING_ICON.test('search: faSearch,')).toBe(true);
    expect(MEANING_ICON.test('restart: faStepBackward,')).toBe(true);
    expect(MEANING_ICON.test('update: faCloudDownloadAlt,')).toBe(true);
    expect(MEANING_ICON.test('history: faClockRotateLeft,')).toBe(true);
    expect(MEANING_ICON.test('history: faHistory,')).toBe(true);
    expect(MEANING_ICON.test('download: faDownload,')).toBe(false);
    expect(MEANING_ICON.test('zoomIn: faMagnifyingGlassPlus,')).toBe(false);
    expect(MEANING_ICON.test('running: faSpinner,')).toBe(false);
    expect(MEANING_ICON.test('switchModel: faPowerOff,')).toBe(false);
    expect(PASS_SYMBOL_TAG.test('<app-icon-refresh />')).toBe(true);
    expect(PASS_SYMBOL_TAG.test('<app-icon-refreshing />')).toBe(false);
  });
});
