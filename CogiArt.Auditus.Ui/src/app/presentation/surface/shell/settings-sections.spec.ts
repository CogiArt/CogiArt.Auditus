// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { CORE_LANGUAGES } from '../../../domain/constants/ui-languages.constants';
import { NAV_ITEMS } from '../nav/nav-items.constants';
import { FRAME_SETTINGS_SECTIONS } from './settings-sections.constants';

const I18N_FOLDER = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..', '..', '..', 'assets', 'i18n');

describe('the settings sections named to the frame', () => {
  it('have ids no page has, as the shell contract asks', () => {
    const ids = [...NAV_ITEMS.map((page) => page.id), ...FRAME_SETTINGS_SECTIONS.map((section) => section.id)];

    expect(new Set(ids).size).toBe(ids.length);
    expect(ids.every((id) => /^[a-z0-9][a-z0-9-]{0,39}$/.test(id))).toBe(true);
  });

  it.each([...CORE_LANGUAGES])('carry texts that exist in %s', (language) => {
    const texts = JSON.parse(readFileSync(join(I18N_FOLDER, `${language}.json`), 'utf8')) as Record<string, unknown>;
    const lookup = (key: string): unknown =>
      texts[key] ?? key.split('.').reduce<unknown>((node, part) => (node as Record<string, unknown> | undefined)?.[part], texts);

    expect(FRAME_SETTINGS_SECTIONS.filter((section) => !lookup(section.labelKey))).toEqual([]);
  });
});
