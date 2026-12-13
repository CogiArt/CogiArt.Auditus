// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The fixed words of a paired browser in the vault card: the longest label the owner may give it (the API's limit), the shown name
 * of each operating system word of chrome.runtime.getPlatformInfo() (brand names, never translated), the separator of the
 * browser line and the separator of the service names of the stored logins.
 */
export const VAULT_DEVICE_LABEL_MAX_LENGTH = 40;

export const VAULT_DEVICE_OS_NAMES: ReadonlyMap<string, string> = new Map<string, string>([
  ['win', 'Windows'],
  ['mac', 'macOS'],
  ['linux', 'Linux'],
  ['cros', 'ChromeOS'],
  ['android', 'Android'],
  ['openbsd', 'OpenBSD'],
  ['fuchsia', 'Fuchsia'],
]);

export const VAULT_DEVICE_PLATFORM_SEPARATOR = ' · ';

export const VAULT_SERVICE_NAME_SEPARATOR = ', ';
