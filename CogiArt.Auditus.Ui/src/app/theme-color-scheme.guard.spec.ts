// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { THEME_OPTIONS } from '@cogiart/common/theme';

const SOURCES = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const DARK_THEMES: readonly string[] = ['dark', 'oled', 'dimmed'];
const DEFAULT_THEME = 'light';

describe('every theme names its colour scheme, so the browser draws scrollbars and controls to match', () => {
  const themes = readFileSync(join(SOURCES, 'assets/standard-styles/color-themes.scss'), 'utf8');

  it.each(THEME_OPTIONS.map((option) => option.value))('%s', (theme) => {
    const selector = theme === DEFAULT_THEME ? ':root {' : `:root[data-theme="${theme}"] {`;
    const block = themes.slice(themes.indexOf(selector), themes.indexOf('}', themes.indexOf(selector)));

    expect(themes).toContain(selector);
    expect(block).toContain(`--colorScheme: ${DARK_THEMES.includes(theme) ? 'dark' : 'light'};`);
  });
});
