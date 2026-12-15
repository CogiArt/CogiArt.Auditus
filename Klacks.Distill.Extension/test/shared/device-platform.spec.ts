// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { browserOf, navigatorBrands, proposedLabel, readDevicePlatform, sharesPlatform } from '../../src/shared/device-platform.js';

const WINDOWS_ARM: chrome.runtime.PlatformInfo = { os: 'win', arch: 'arm64', nacl_arch: 'arm' } as chrome.runtime.PlatformInfo;

describe('device platform', () => {
  it('names the browser by the first known brand and falls back to Chromium', () => {
    expect(browserOf([{ brand: 'Chromium' }, { brand: 'Google Chrome' }])).toBe('Chrome');
    expect(browserOf([{ brand: 'Not.A/Brand' }, { brand: 'Microsoft Edge' }])).toBe('Edge');
    expect(browserOf([{ brand: 'Chromium' }])).toBe('Chromium');
    expect(browserOf(undefined)).toBe('Chromium');
  });

  it('reads the brands from the navigator, and none from a navigator without userAgentData', () => {
    const brands = [{ brand: 'Brave' }];
    expect(navigatorBrands({ userAgentData: { brands } } as unknown as Navigator)).toEqual(brands);
    expect(navigatorBrands({} as Navigator)).toBeUndefined();
    expect(navigatorBrands(undefined)).toBeUndefined();
  });

  it('reads the operating system and architecture, and none when the browser does not answer', async () => {
    const edge = [{ brand: 'Microsoft Edge' }];

    expect(await readDevicePlatform({ getPlatformInfo: async () => WINDOWS_ARM }, edge)).toEqual({ browser: 'Edge', os: 'win', arch: 'arm64' });
    expect(await readDevicePlatform({ getPlatformInfo: async () => Promise.reject(new Error('no')) }, edge)).toEqual({
      browser: 'Edge',
      os: null,
      arch: null,
    });
  });

  it('proposes browser, operating system and architecture as the label, leaving out what is unknown', () => {
    expect(proposedLabel({ browser: 'Edge', os: 'win', arch: 'arm64' })).toBe('Edge · Windows · arm64');
    expect(proposedLabel({ browser: 'Chrome', os: 'mac', arch: null })).toBe('Chrome · macOS');
    expect(proposedLabel({ browser: 'Chromium', os: null, arch: null })).toBe('Chromium');
  });

  it('shares the platform only when both signs say Chromium: no getBrowserInfo and brands listed', () => {
    const chromium = { getPlatformInfo: async () => WINDOWS_ARM };
    const firefox = { getPlatformInfo: async () => WINDOWS_ARM, getBrowserInfo: async () => ({ name: 'Firefox' }) };
    expect(sharesPlatform(chromium, [{ brand: 'Chromium' }])).toBe(true);
    expect(sharesPlatform(chromium, undefined)).toBe(false);
    expect(sharesPlatform(firefox, undefined)).toBe(false);
    expect(sharesPlatform(firefox, [{ brand: 'Chromium' }])).toBe(false);
  });

  it('names Opera by its brand', () => {
    expect(browserOf([{ brand: 'Chromium' }, { brand: 'Not?A_Brand' }, { brand: 'Opera' }])).toBe('Opera');
  });
});
