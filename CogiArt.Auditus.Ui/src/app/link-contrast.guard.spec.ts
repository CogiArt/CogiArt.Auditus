// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard: in every theme the text link and its hover colour are declared by the theme block itself, in hex and in rgb form, and keep
 * a contrast of at least 4.5:1 on the card, the page and the sub-cards. The red of errors keeps it there and on the form field, the
 * quiet grey on the card, the page and the form field, the listed small texts on the sub-cards they stand on. The arrow of a
 * select field is drawn in the text colour of the field. The blue of a command outside the role carries white words, and the old red of
 * the themes stands only for signs, never for words.
 */

import { readdirSync, readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { THEME_OPTIONS } from '@cogiart/common/theme';

const SOURCES = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const DEFAULT_THEME = 'light';
const TEXT_MINIMUM_RATIO = 4.5;
const LINK_COLOURS: readonly string[] = ['--bs-link-color', '--bs-link-hover-color'];
const BACKGROUNDS: readonly string[] = ['--backgroundColorCard', '--backgroundColorWorkplace', '--backgroundColorSubCards'];
const SUB_CARD_BACKGROUND = '--backgroundColorSubCards';
const FIELD_BACKGROUND = '--standartTextBackground';
const PLAIN_BACKGROUNDS: readonly string[] = ['--backgroundColorCard', '--backgroundColorWorkplace', FIELD_BACKGROUND];
const TEXT_COLOURS: readonly (readonly [string, readonly string[]])[] = [
  ['--colorInvalid', [...PLAIN_BACKGROUNDS, SUB_CARD_BACKGROUND]],
  ['--colorInactive', PLAIN_BACKGROUNDS],
];
const SIGN_MINIMUM_RATIO = 3;
const SIGN_RED = '--standartRedColor';
const COMMAND_BLUES: readonly string[] = ['--primaryActionColor', '--primaryActionHoverColor'];
const WORKPLACE = 'app/presentation/workplace';
/** Small text that stands on a sub-card, where the pale text colours are not readable. */
const TEXT_ON_SUB_CARDS: readonly (readonly [string, string])[] = [
  [`${WORKPLACE}/dashboard/dashboard.component.scss`, 'top-time'],
  [`${WORKPLACE}/messages/messages.component.scss`, 'state-pending'],
  [`${WORKPLACE}/profile/profile-picture/profile-picture.component.scss`, 'fileupload'],
  [`${WORKPLACE}/profile/profile-picture/profile-picture.component.scss`, 'ddinfo'],
];

const channelsOf = (value: string): number[] => {
  if (value === 'white') {
    return [255, 255, 255];
  }
  if (value === 'red') {
    return [255, 0, 0];
  }
  const rgb = value.match(/^rgb\((\d+),\s*(\d+),\s*(\d+)\)$/);
  if (rgb) {
    return rgb.slice(1).map(Number);
  }
  const hex = value.match(/^#([0-9a-f]{6})$/i);
  if (!hex) {
    throw new Error(`not a colour this guard reads: ${value}`);
  }
  return [0, 2, 4].map((start) => parseInt(hex[1].slice(start, start + 2), 16));
};

const luminance = (value: string): number => {
  const [red, green, blue] = channelsOf(value).map((channel) => {
    const scaled = channel / 255;
    return scaled <= 0.03928 ? scaled / 12.92 : ((scaled + 0.055) / 1.055) ** 2.4;
  });
  return 0.2126 * red + 0.7152 * green + 0.0722 * blue;
};

const contrast = (first: string, second: string): number => {
  const [lighter, darker] = [luminance(first), luminance(second)].sort((a, b) => b - a);
  return (lighter + 0.05) / (darker + 0.05);
};

const themes = readFileSync(join(SOURCES, 'assets/standard-styles/color-themes.scss'), 'utf8');

const declarationsOf = (theme: string): Map<string, string> => {
  const selector = theme === DEFAULT_THEME ? ':root {' : `:root[data-theme="${theme}"] {`;
  const block = themes.slice(themes.indexOf(selector), themes.indexOf('\n}', themes.indexOf(selector)));
  return new Map(Array.from(block.matchAll(/(--[\w-]+)\s*:\s*([^;]+);/g), (match) => [match[1], match[2].trim()]));
};

/** The declarations as the browser sees them: what a theme does not declare comes from the default theme. */
const effectiveDeclarationsOf = (theme: string): Map<string, string> => new Map([...declarationsOf(DEFAULT_THEME), ...declarationsOf(theme)]);

describe('the text links stay readable in every theme', () => {
  it.each(THEME_OPTIONS.map((option) => option.value))('%s', (theme) => {
    const declarations = declarationsOf(theme);
    const missing = [...LINK_COLOURS.flatMap((name) => [name, `${name}-rgb`]), ...BACKGROUNDS].filter((name) => !declarations.has(name));
    expect(missing).toEqual([]);

    for (const name of LINK_COLOURS) {
      const colour = declarations.get(name)!;
      expect(declarations.get(`${name}-rgb`)).toBe(channelsOf(colour).join(', '));
      for (const background of BACKGROUNDS) {
        expect(contrast(colour, declarations.get(background)!), `${name} on ${background}`).toBeGreaterThanOrEqual(TEXT_MINIMUM_RATIO);
      }
    }
  });
});

describe.each(TEXT_COLOURS)('%s stays readable in every theme', (colour, backgrounds) => {
  it.each(THEME_OPTIONS.map((option) => option.value))('%s', (theme) => {
    const declarations = effectiveDeclarationsOf(theme);
    const failures = backgrounds
      .map((background) => ({ background, ratio: contrast(declarations.get(colour)!, declarations.get(background)!) }))
      .filter(({ ratio }) => ratio < TEXT_MINIMUM_RATIO)
      .map(({ background, ratio }) => `${colour} on ${background} is ${ratio.toFixed(2)}:1`);
    expect(failures).toEqual([]);
  });
});

describe('the commands and the red', () => {
  it.each(THEME_OPTIONS.map((option) => option.value))('the words of a blue command and the red signs on a card are visible in the theme %s', (theme) => {
    const declarations = effectiveDeclarationsOf(theme);
    const hovered = declarations.get('--standartHoverBackground')!.replace('var(--backgroundColorHover)', declarations.get('--backgroundColorHover')!);
    expect(contrast(declarations.get('--standartTextColor')!, hovered), 'menu entry under the pointer').toBeGreaterThanOrEqual(TEXT_MINIMUM_RATIO);
    for (const blue of COMMAND_BLUES) {
      expect(contrast(declarations.get('--onAccent')!, declarations.get(blue)!), blue).toBeGreaterThanOrEqual(TEXT_MINIMUM_RATIO);
    }
    expect(contrast(declarations.get(SIGN_RED)!, declarations.get('--backgroundColorCard')!)).toBeGreaterThanOrEqual(SIGN_MINIMUM_RATIO);
  });

  it('writes no words in the red of the signs and none on it', () => {
    const files = readdirSync(SOURCES, { recursive: true, encoding: 'utf8' }).filter((file) => file.endsWith('.scss'));
    const users = files.filter((file) => {
      const scss = readFileSync(join(SOURCES, file), 'utf8');
      return /(?:^|[\s;{])color:\s*var\(--(?:standartRedColor|dangerActionColor)\)/m.test(scss) || file.endsWith('modal-buttons.scss') && /standartRedColor|dangerActionColor/.test(scss);
    });
    expect(users).toEqual([]);
  });
});

describe('the public pages inside the house', () => {
  it('are as high as the area of the frame, not as the window, so their end can be reached', () => {
    const card = readFileSync(join(SOURCES, 'app/presentation/auth/_auth-card.scss'), 'utf8');

    expect(card).toMatch(/:host-context\(\.surface-app\) \{\s*display: block;\s*height: 100%;\s*\}\s*:host-context\(\.surface-app\) \.background \{\s*height: 100%;/);
  });
});

describe('the small text on sub-cards stays readable in every theme', () => {
  it.each(TEXT_ON_SUB_CARDS)('%s, .%s', (file, selector) => {
    const block = new RegExp(`^\\.${selector} \\{([^}]*)\\}`, 'm').exec(readFileSync(join(SOURCES, file), 'utf8'))?.[1] ?? '';
    const token = /^\s*color:\s*var\((--[\w-]+)\);/m.exec(block)?.[1] ?? '';
    expect(token).not.toBe('');
    const failures = THEME_OPTIONS.map(({ value: theme }) => ({ theme, declarations: effectiveDeclarationsOf(theme) }))
      .map(({ theme, declarations }) => ({ theme, ratio: contrast(declarations.get(token)!, declarations.get(SUB_CARD_BACKGROUND)!) }))
      .filter(({ ratio }) => ratio < TEXT_MINIMUM_RATIO)
      .map(({ theme, ratio }) => `${theme}: ${token} is ${ratio.toFixed(2)}:1`);
    expect(failures).toEqual([]);
  });
});

describe('the arrow of a select field stays visible in every theme', () => {
  const styles = (file: string): string => readFileSync(join(SOURCES, 'assets/standard-styles', file), 'utf8');

  it('is drawn from a colour of the theme, not from the fixed dark picture of Bootstrap', () => {
    expect(styles('standard-controls.scss')).toMatch(/^select\.form-select \{[^}]*--bs-form-select-bg-img: var\(--selectArrowImage\);/m);
    expect(styles('standard-tokens.scss')).toMatch(/--selectArrowImage:[^;]*var\(--controlArrowColor\)/);
    // The settings cards of the shared library draw their arrow from this token.
    expect(styles('standard-tokens.scss')).toMatch(/--selectChevronImage:[^;]*var\(--controlArrowColor\)/);
    expect(declarationsOf(DEFAULT_THEME).get('--controlArrowColor')).toBe('var(--standartTextColor)');
  });

  it.each(THEME_OPTIONS.map((option) => option.value))('%s', (theme) => {
    const declarations = effectiveDeclarationsOf(theme);
    const ratio = contrast(declarations.get('--standartTextColor')!, declarations.get(FIELD_BACKGROUND)!);
    expect(ratio).toBeGreaterThanOrEqual(TEXT_MINIMUM_RATIO);
  });
});
