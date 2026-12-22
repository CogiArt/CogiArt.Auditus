// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether the client shell loads the input bar and the panel again when it folds the bar. While it does, a fold loses a running
 * answer, an open card and typed text, so the bar refuses to fold then. THIS IS THE PLACE to change once the shell only hides on
 * fold (Ianus package I2, role flag keep_on_fold): make the factory answer false, and only if every installed shell does so,
 * because an older shell would lose that content again.
 */
import { InjectionToken } from '@angular/core';

export const SHELL_RELOADS_ON_FOLD = new InjectionToken<boolean>('SHELL_RELOADS_ON_FOLD', { providedIn: 'root', factory: () => true });
