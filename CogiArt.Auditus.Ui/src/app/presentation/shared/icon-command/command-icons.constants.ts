// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one vocabulary of command symbols that carry a meaning across the whole app: one meaning, one symbol, and a symbol never
 * stands for two meanings. Circling arrows belong to the pass alone, so no other command may look like a start of a pass.
 * - fetchNow: the symbol of the nav item "Abruf" (a component, not a FontAwesome icon); only on a command that starts a pass
 * - lookUp: a magnifying glass; looks something up and changes nothing: search, read a view again, check a state again, ask
 *   again after a connection problem, check an entry, look which providers answer
 * - restart: a step back to the start; begins a thing again from the beginning (a sign-in or a link, a stopped helper program)
 * - updateList: a cloud with an arrow down; fetches a current list from a provider (the model list)
 * - undo: an arrow turning left; puts an earlier or original value back (undo an action, the original text, the standard value)
 */
import { faBackwardStep, faCloudArrowDown, faMagnifyingGlass, faRotateLeft } from '@fortawesome/free-solid-svg-icons';
import { IconRefreshComponent } from '../../icons/icon-refresh.component';

export const COMMAND_ICONS = {
  lookUp: faMagnifyingGlass,
  restart: faBackwardStep,
  updateList: faCloudArrowDown,
  undo: faRotateLeft,
} as const;

export const COMMAND_ICON_COMPONENTS = {
  fetchNow: IconRefreshComponent,
} as const;
