// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard: in every theme the text link and its hover colour are declared by the theme block itself, in hex and in rgb form, and keep
 * a contrast of at least 4.5:1 on the card, the page and the sub-cards.
 */

import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { THEME_OPTIONS } from '@cogiart/common/theme';

const SOURCES = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const DEFAULT_THEME = 'light';
const TEXT_MINIMUM_RATIO = 4.5;
const LINK_COLOURS: readonly string[] = ['--bs-link-color', '--bs-link-hover-color'];
const BACKGROUNDS: readonly string[] = ['--backgroundColorCard', '--backgroundColorWorkplace', '--backgroundColorSubCards'];

const channelsOf = (value: string): number[] => {
  if (value === 'white') {
    return [255, 255, 255];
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

describe('the text links stay readable in every theme', () => {
  const themes = readFileSync(join(SOURCES, 'assets/standard-styles/color-themes.scss'), 'utf8');

  const declarationsOf = (theme: string): Map<string, string> => {
    const selector = theme === DEFAULT_THEME ? ':root {' : `:root[data-theme="${theme}"] {`;
    const block = themes.slice(themes.indexOf(selector), themes.indexOf('}', themes.indexOf(selector)));
    return new Map(Array.from(block.matchAll(/(--[\w-]+)\s*:\s*([^;]+);/g), (match) => [match[1], match[2].trim()]));
  };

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
