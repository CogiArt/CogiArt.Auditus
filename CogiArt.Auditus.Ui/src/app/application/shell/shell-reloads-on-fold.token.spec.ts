// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { KC_SHELL_MARKER } from '@cogiart/common/core';
import { SHELL_RELOADS_ON_FOLD } from './shell-reloads-on-fold.token';

describe('SHELL_RELOADS_ON_FOLD', () => {
  afterEach(() => Reflect.deleteProperty(window, KC_SHELL_MARKER));

  const reloads = (marker: unknown): boolean => {
    if (marker !== undefined) Reflect.set(window, KC_SHELL_MARKER, marker);
    return TestBed.inject(SHELL_RELOADS_ON_FOLD);
  };

  it('is false only when the shell says it keeps the pages on fold', () => {
    expect(reloads(Object.freeze({ contract: 2, keepsOnFold: true }))).toBe(false);
  });

  it.each([
    ['there is no marker', undefined],
    ['an older shell', { contract: 1 }],
    ['the shell says no', { contract: 2, keepsOnFold: false }],
    ['the value is not a boolean', { contract: 2, keepsOnFold: 'true' }],
  ])('stays true when %s', (_, marker) => {
    expect(reloads(marker)).toBe(true);
  });
});
