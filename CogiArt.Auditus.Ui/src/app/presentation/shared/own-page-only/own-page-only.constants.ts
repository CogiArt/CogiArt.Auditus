// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** What a press inside a guarded area counts as using: everything that can write or open a dialog that writes. */
export const OWN_PAGE_CONTROLS = 'button, input, select, textarea, label, [role="switch"], [contenteditable="true"]';
/** What stays usable there: what only shows or hides something of the page, and the switch for reading answers aloud. */
export const OWN_PAGE_FREE =
  'app-explanation, app-explain-button, app-simple-pagination, .section-header, [data-page-free], ' +
  // The library's voice card: explanations, the sample and reading again write nothing, speech interruption is kept by the
  // browser for the page that is open, so it has to be switched here, and reading answers aloud is taken from a page of several apps.
  // The choice of the voice is not listed and stays with Auditus' own page.
  '#kc-voice-replies, label[for="kc-voice-replies"], ' +
  'kc-explanation, kc-explain-button, #kc-voice-sample, #kc-voice-sample-stop, #kc-voice-status-refresh, #kc-voice-reload, ' +
  '#kc-voice-barge-in, label[for="kc-voice-barge-in"]';
export const OWN_PAGE_PRESS_KEYS: readonly string[] = ['Enter', ' '];
export const OWN_PAGE_PASSING_KEYS: readonly string[] = ['Tab', 'Shift', 'Escape'];
export const OWN_PAGE_HELD_EVENTS: readonly string[] = ['click', 'pointerdown', 'keydown', 'submit', 'drop', 'paste'];
export const WEB_PROTOCOLS: readonly string[] = ['http:', 'https:'];
