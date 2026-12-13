// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheck, faXmark } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../shared/icon-command/command-icons.constants';

export const ASSISTANT_ACTION_CARD_ICONS = {
  confirm: faCheck,
  cancel: faXmark,
  undo: COMMAND_ICONS.undo,
} as const;
