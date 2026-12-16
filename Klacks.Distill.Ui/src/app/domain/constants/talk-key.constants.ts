// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The key that is held to talk while the talk mode of the assistant bar is on: how long it must be held in a field that already
 * has text before it counts as talking and not as a typed space, and which elements keep the key for themselves
 * (also everything while a dialog is open).
 */
export const TalkKey = {
  KEY: ' ',
  CANCEL_KEY: 'Escape',
  HOLD_MS: 300,
  MIN_RECORDING_MS: 300,
  OWN_USE_SELECTOR:
    'a, button, input, select, textarea, summary, audio, video, iframe, [contenteditable], [tabindex], [role="dialog"], .modal-open',
} as const;
