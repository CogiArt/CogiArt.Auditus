// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One paired browser as the settings list shows it: never its token, only its names, its platform and when it was paired, last used
 * and disconnected.
 * @param id - The id of the browser
 * @param name - The browser line the extension gave at pairing
 * @param label - The owner's name for its computer; null until given
 * @param os - The operating system word the extension reported (chrome.runtime.PlatformOs); null when unknown
 * @param arch - The architecture word the extension reported (chrome.runtime.PlatformArch); null when unknown
 * @param createdUtc - When the extension was paired (UTC)
 * @param lastUsedUtc - When it last asked for the vault (UTC); null when never
 * @param revokedUtc - When the owner disconnected it (UTC); null while it is active
 * @param extensionVersion - The last extension version it sent; null until one was seen
 * @param extensionTooOld - Whether that version is too old for this server
 */
export interface VaultDeviceSummary {
  readonly id: string;
  readonly name: string;
  readonly label: string | null;
  readonly os: string | null;
  readonly arch: string | null;
  readonly createdUtc: string;
  readonly lastUsedUtc: string | null;
  readonly revokedUtc: string | null;
  readonly extensionVersion: string | null;
  readonly extensionTooOld: boolean;
}
