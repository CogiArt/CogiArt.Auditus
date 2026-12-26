// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** What a press inside a guarded area counts as using: everything that can write or open a dialog that writes. */
export const OWN_PAGE_CONTROLS = 'button, input, select, textarea, label, [role="switch"], [contenteditable="true"]';
/** What stays usable there: what only shows or hides something of the page. */
export const OWN_PAGE_FREE =
  'app-explanation, app-explain-button, app-simple-pagination, .section-header, [data-page-free], ' +
  // The library's voice card: its explanations, playing a sample and asking for the status again write nothing.
  'kc-explanation, kc-explain-button, #kc-voice-sample, #kc-voice-sample-stop, #kc-voice-status-refresh';
export const OWN_PAGE_PRESS_KEYS: readonly string[] = ['Enter', ' '];
export const OWN_PAGE_PASSING_KEYS: readonly string[] = ['Tab', 'Shift', 'Escape'];
export const OWN_PAGE_HELD_EVENTS: readonly string[] = ['click', 'pointerdown', 'keydown', 'submit', 'drop', 'paste'];
export const WEB_PROTOCOLS: readonly string[] = ['http:', 'https:'];
