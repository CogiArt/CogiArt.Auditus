// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readdirSync, readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';

const APP = dirname(fileURLToPath(import.meta.url));
const SOURCES = resolve(APP, '..');
const STYLES = join(SOURCES, 'assets/standard-styles');
const COMMON_BAR = resolve(APP, '../../../common/CogiArt.Common/CogiArt.Common.Ui/src/bar');
const ROLE_TOKENS = resolve(APP, '../../../common/CogiArt.Common/CogiArt.Common.Ui/src/core/styles/standard-styles/kc-role-tokens.scss');
const ACTION_TOKENS = resolve(APP, '../../../common/CogiArt.Common/CogiArt.Common.Ui/src/core/styles/standard-styles/kc-action-tokens.scss');
// Set on the page at run time by the bar of a frame outside; the dock reads it with a fallback of its own.
const SET_AT_RUN_TIME: readonly string[] = ['--kcOuterBarHeight'];
const APP_BARS: readonly string[] = ['presentation/bar/bar.component.scss', 'presentation/surface/assistant-bar/assistant-bar.component.scss'];
const DRAWN_BY_THE_LIBRARY = /^\s*(border|border-radius|border-color|background|background-color|box-shadow|padding|padding-inline)\s*:/m;

const stylesheets = (directory: string): string[] =>
  readdirSync(directory, { recursive: true })
    .map(String)
    .filter((file) => file.endsWith('.scss'))
    .map((file) => readFileSync(join(directory, file), 'utf8'));

const fieldRules = (source: string): string[] => [...source.matchAll(/[^{}]*\.bar-input[^{}]*\{([^}]*)\}/g)].map((match) => match[1]);

describe('the pill form of the shared bar', () => {
  it('finds every token the bar of the library reads in the styles of the app', () => {
    const loaded = [...stylesheets(STYLES), readFileSync(ROLE_TOKENS, 'utf8'), readFileSync(ACTION_TOKENS, 'utf8'), ...stylesheets(COMMON_BAR)];
    const defined = new Set([...SET_AT_RUN_TIME, ...loaded.flatMap((source) => [...source.matchAll(/(--[A-Za-z0-9-]+)\s*:/g)].map((match) => match[1]))]);
    const read = new Set(stylesheets(COMMON_BAR).flatMap((source) => [...source.matchAll(/var\((--[A-Za-z0-9-]+)/g)].map((match) => match[1])));

    expect(read.size).toBeGreaterThan(20);
    expect([...read].filter((token) => !defined.has(token))).toEqual([]);
  });

  it.each(APP_BARS)('leaves the edge, the fill and the inner space of the field to the library in %s', (file) => {
    const rules = fieldRules(readFileSync(join(APP, file), 'utf8'));

    expect(rules.length).toBeGreaterThan(0);
    expect(rules.filter((rule) => DRAWN_BY_THE_LIBRARY.test(rule))).toEqual([]);
  });
});
