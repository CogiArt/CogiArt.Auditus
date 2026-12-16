// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Which packed vault extension fits the browser the owner is using: Firefox (its user agent names "Firefox/") gets the Firefox package,
 * every other browser (Chrome, Edge, Opera and the other Chromium browsers) the Chromium package. otherVaultExtensionTarget names the
 * package the card offers as the second choice.
 * @param userAgent - The browser's user agent string; empty when unknown
 * @param target - The package on offer
 */
import { VaultExtensionTarget } from '../models/vault/vault-extension-target.type';

const FIREFOX_MARK = 'Firefox/';

export function vaultExtensionTargetOf(userAgent: string): VaultExtensionTarget {
  return userAgent.includes(FIREFOX_MARK) ? 'firefox' : 'chromium';
}

export function otherVaultExtensionTarget(target: VaultExtensionTarget): VaultExtensionTarget {
  return target === 'firefox' ? 'chromium' : 'firefox';
}
