// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The store targets of the vault extension and the manifest each one gets from the shared static/manifest.json. Chromium (Chrome Web
 * Store, Edge Add-ons, Opera addons) starts the background module as a service worker and has no use for the Firefox settings; Firefox
 * (addons.mozilla.org) starts the same module as an event page and has no use for the Chromium minimum. Everything else stays as it is.
 * @param manifest - The parsed shared manifest (left unchanged)
 * @param target - One of STORE_TARGETS
 * @returns A new manifest object for that target
 */
export const CHROMIUM_TARGET = 'chromium';
export const FIREFOX_TARGET = 'firefox';
export const STORE_TARGETS = [CHROMIUM_TARGET, FIREFOX_TARGET];

const CHROMIUM_ONLY_KEYS = ['minimum_chrome_version'];
const FIREFOX_ONLY_KEYS = ['browser_specific_settings'];

export function targetManifest(manifest, target) {
  const copy = structuredClone(manifest);
  const { service_worker: serviceWorker, scripts, ...background } = copy.background;
  if (target === CHROMIUM_TARGET) {
    for (const key of FIREFOX_ONLY_KEYS) delete copy[key];
    copy.background = { service_worker: serviceWorker, ...background };
    return copy;
  }
  if (target === FIREFOX_TARGET) {
    for (const key of CHROMIUM_ONLY_KEYS) delete copy[key];
    copy.background = { scripts, ...background };
    return copy;
  }
  throw new Error(`Unknown store target: ${target}`);
}
