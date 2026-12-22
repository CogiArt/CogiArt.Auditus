// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether the client shell loads the input bar and the panel again when it folds the bar. While it does, a fold loses a running
 * answer, an open card and typed text, so the bar refuses to fold then. A newer shell says in its marker (shell contract 2)
 * that folding only hides the windows (keepsOnFold: true); without that word the shell is taken to load them again.
 */
import { DOCUMENT } from '@angular/common';
import { inject, InjectionToken } from '@angular/core';
import { KC_SHELL_MARKER } from '@cogiart/common/core';

const KEEPS_ON_FOLD = 'keepsOnFold';

export const SHELL_RELOADS_ON_FOLD = new InjectionToken<boolean>('SHELL_RELOADS_ON_FOLD', {
  providedIn: 'root',
  factory: () => {
    const view = inject(DOCUMENT).defaultView;
    const marker: unknown = view === null ? null : Reflect.get(view, KC_SHELL_MARKER);
    return !(typeof marker === 'object' && marker !== null && Reflect.get(marker, KEEPS_ON_FOLD) === true);
  },
});
