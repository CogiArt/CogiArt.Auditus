// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Exact, shrink-only allowlist of the style-tokens guard: every file that still writes look values as literals, with the exact
 * number of offending declarations, style bindings or inline styles blocks. A migrated file is removed, a partly migrated file gets
 * its lower count; nothing may be added. Migration packages 2 to 4 of docs/style-tokens.md empty it.
 */
export const STYLE_TOKEN_ALLOWLIST: Readonly<Record<string, number>> = {
  'src/app/presentation/workplace/dashboard/_dashboard-controls.scss': 3,
  'src/app/presentation/workplace/dashboard/dashboard.component.scss': 50,
  'src/app/presentation/workplace/dashboard/day-bar-chart/day-bar-chart.component.scss': 2,
  'src/app/presentation/workplace/dashboard/tile-error/tile-error.component.scss': 1,
  'src/app/presentation/workplace/messages/messages.component.scss': 14,
  'src/app/presentation/workplace/notes/hide-sender/hide-sender-dialog.component.scss': 10,
  'src/app/presentation/workplace/notes/keyboard/note-shortcuts-dialog/note-shortcuts-dialog.component.scss': 6,
  'src/app/presentation/workplace/notes/note-state-actions/note-state-actions.component.scss': 3,
  'src/app/presentation/workplace/notes/note-state-tabs/note-state-tabs.component.scss': 7,
  'src/app/presentation/workplace/notes/notes-filter-menu/notes-filter-menu.component.scss': 8,
  'src/app/presentation/workplace/notes/notes.component.scss': 45,
  'src/app/presentation/workplace/private-destinations/private-destinations-card.component.scss': 6,
  'src/app/presentation/workplace/profile/profile-passkeys/profile-passkeys.component.scss': 12,
  'src/app/presentation/workplace/run/run.component.scss': 20,
  'src/app/presentation/workplace/sender-block/sender-block-card.component.scss': 5,
  'src/app/presentation/workplace/settings/settings.component.scss': 6,
  'src/app/presentation/workplace/speech/speech-glossary-card.component.scss': 7,
  'src/app/presentation/workplace/speech/speech-microphone-test-card.component.scss': 15,
  'src/app/presentation/workplace/speech/speech-settings-card.component.scss': 5,
  'src/app/presentation/workplace/speech/speech-voice-card.component.scss': 5,
  'src/app/presentation/workplace/vault/vault-settings-card.component.scss': 18,
};
