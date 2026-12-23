// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard: the command buttons of modal-buttons.scss, which also sit in cards, take the action colours of CogiArt.Common, so that
 * they wear the role colour inside the frame and in dialogs alike.
 */
import { readFileSync } from 'fs';
import { dirname, join } from 'path';
import { fileURLToPath } from 'url';

const PARTIAL = join(dirname(fileURLToPath(import.meta.url)), '..', 'assets/standard-styles/modal-buttons.scss');
const THEME_ACTION_COLOUR = /var\(--(?:primaryAction(?:Hover)?Color|accent(?:Hover)?Color)\)/g;

describe('command buttons take the action colours of the role', () => {
  it('names no action colour of the theme in modal-buttons.scss', () => {
    expect(readFileSync(PARTIAL, 'utf8').match(THEME_ACTION_COLOUR) ?? []).toEqual([]);
  });
});
