// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the extension can tell about the browser it runs in without an extra permission, in Chromium-based browsers (Chrome, Edge,
 * Opera) only: the browser from the brands of navigator.userAgentData (anything unknown is "Chromium") and the operating system and
 * architecture from chrome.runtime.getPlatformInfo() (null when the browser does not answer). The platform is shared only when two
 * independent signs say Chromium: the runtime has no getBrowserInfo (a Firefox-only API) and the navigator lists brands (Firefox has
 * no userAgentData). Otherwise, in Firefox, nothing about the browser or the platform is read, proposed or sent (owner decision
 * 2026-12-15: Mozilla's data consent would count it as technical data); the owner names the device himself. A browser cannot read the name of its computer, so the
 * proposed label is browser, operating system and architecture (for example "Edge · Windows · arm64") and the owner replaces it
 * with the name of the computer.
 * @param runtime - The runtime API that answers getPlatformInfo (and has getBrowserInfo in Firefox)
 * @param navigatorOf - The navigator whose userAgentData lists the brands
 * @param brands - The brands of the browser, undefined when it lists none
 * @param platform - What was read
 */
import type { DevicePlatform } from './device-platform.interface.js';
import type { PlatformRuntime } from './platform-runtime.interface.js';
import type { UserAgentBrand } from './user-agent-brand.interface.js';

const BROWSER_BRANDS: ReadonlyMap<string, string> = new Map([
  ['Microsoft Edge', 'Edge'],
  ['Google Chrome', 'Chrome'],
  ['Brave', 'Brave'],
  ['Opera', 'Opera'],
  ['Vivaldi', 'Vivaldi'],
]);
const FALLBACK_BROWSER = 'Chromium';

const OS_NAMES: ReadonlyMap<string, string> = new Map([
  ['win', 'Windows'],
  ['mac', 'macOS'],
  ['linux', 'Linux'],
  ['cros', 'ChromeOS'],
  ['android', 'Android'],
  ['openbsd', 'OpenBSD'],
  ['fuchsia', 'Fuchsia'],
]);
const LABEL_SEPARATOR = ' · ';

export function navigatorBrands(navigatorOf: Navigator | undefined): readonly UserAgentBrand[] | undefined {
  return (navigatorOf as (Navigator & { userAgentData?: { brands?: readonly UserAgentBrand[] } }) | undefined)?.userAgentData?.brands;
}

export function browserOf(brands: readonly UserAgentBrand[] | undefined): string {
  for (const { brand } of brands ?? []) {
    const name = BROWSER_BRANDS.get(brand);
    if (name !== undefined) return name;
  }
  return FALLBACK_BROWSER;
}

export function sharesPlatform(runtime: PlatformRuntime, brands: readonly UserAgentBrand[] | undefined): boolean {
  return runtime.getBrowserInfo === undefined && brands !== undefined;
}

export async function readDevicePlatform(
  runtime: PlatformRuntime,
  brands: readonly UserAgentBrand[] | undefined,
): Promise<DevicePlatform> {
  const browser = browserOf(brands);
  try {
    const info = await runtime.getPlatformInfo();
    return { browser, os: info.os, arch: info.arch };
  } catch {
    return { browser, os: null, arch: null };
  }
}

export function proposedLabel(platform: DevicePlatform): string {
  const os = platform.os === null ? null : (OS_NAMES.get(platform.os) ?? platform.os);
  return [platform.browser, os, platform.arch].filter((part): part is string => part !== null).join(LABEL_SEPARATOR);
}
