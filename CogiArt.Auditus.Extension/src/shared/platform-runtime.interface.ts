// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The part of the runtime API the device platform reads: getPlatformInfo in every browser, and getBrowserInfo, which only Firefox
 * offers (absent in Chromium-based browsers).
 */
export interface PlatformRuntime {
  getPlatformInfo(): Promise<chrome.runtime.PlatformInfo>;
  getBrowserInfo?: () => Promise<{ name: string }>;
}
