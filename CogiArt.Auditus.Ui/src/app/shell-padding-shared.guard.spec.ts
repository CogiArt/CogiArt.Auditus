// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard: the sticky head of the notes page cancels the padding of the shell's scrolling main area with a negative margin and
 * repeats it as its own padding and offset. Both take it from the same two tokens (--shellPaddingBlock, --shellPaddingInline in
 * standard-tokens.scss), so changing the shell padding cannot leave the notes head shifted or with a gap. The test DOM does not
 * resolve custom properties, so the check reads the stylesheets.
 */
import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { scssDeclarations } from './testing/style-tokens.testing';

const UI_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
const TOKENS = 'src/assets/standard-styles/standard-tokens.scss';
const FRAME = '../common/CogiArt.Common/CogiArt.Common.Ui/src/frame/kc-app-frame.component.scss';
const NOTES = 'src/app/presentation/workplace/notes/notes.component.scss';
const BLOCK = 'var(--shellPaddingBlock)';
const INLINE = 'var(--shellPaddingInline)';

const source = (file: string): string => readFileSync(join(UI_ROOT, file), 'utf8');

function declarationsOf(file: string, selector: string): Record<string, string> {
  const body = source(file).match(new RegExp(`(?:^|\\n)${selector.replace('.', '\\.')}\\s*\\{([^}]*)\\}`))?.[1] ?? '';
  return Object.fromEntries(scssDeclarations(`a{${body}}`).map((declaration) => [declaration.property, declaration.value]));
}

describe('the notes sticky head and the shell share one padding', () => {
  it('defines the shell padding once as tokens', () => {
    const properties = scssDeclarations(source(TOKENS)).map((declaration) => declaration.property);

    expect(properties).toContain('--shellPaddingBlock');
    expect(properties).toContain('--shellPaddingInline');
  });

  it('finds the main area of the shared frame padded with those tokens', () => {
    const main = declarationsOf(FRAME, '.kc-frame-main');
    const barSpace = declarationsOf(FRAME, '.kc-frame-main-bar-space');

    expect(main['padding']).toBe(`${BLOCK} ${INLINE}`);
    expect(barSpace['padding-bottom'].startsWith(`calc(${BLOCK} +`)).toBe(true);
  });

  it('cancels and repeats exactly that padding in the sticky head of the notes page', () => {
    const sticky = declarationsOf(NOTES, '.notes-sticky');

    expect(sticky['top']).toBe(`calc(-1 * ${BLOCK})`);
    expect(sticky['margin']).toBe(`calc(-1 * ${BLOCK}) calc(-1 * ${INLINE}) 0`);
    expect(sticky['padding']).toBe(`${BLOCK} ${INLINE}`);
  });
});
