// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { otherVaultExtensionTarget, vaultExtensionTargetOf } from './vault-extension-target.helper';

const FIREFOX = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:153.0) Gecko/20100101 Firefox/153.0';
const CHROME = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36';
const EDGE = `${CHROME} Edg/143.0.0.0`;
const OPERA = `${CHROME} OPR/127.0.0.0`;

describe('vaultExtensionTargetOf', () => {
  it('gives Firefox the Firefox package', () => {
    expect(vaultExtensionTargetOf(FIREFOX)).toBe('firefox');
  });

  it.each([CHROME, EDGE, OPERA, ''])('gives Chrome, Edge, Opera and an unknown browser the Chromium package (%s)', (userAgent) => {
    expect(vaultExtensionTargetOf(userAgent)).toBe('chromium');
  });

  it('offers the other package as the second choice', () => {
    expect(otherVaultExtensionTarget('chromium')).toBe('firefox');
    expect(otherVaultExtensionTarget('firefox')).toBe('chromium');
  });
});
