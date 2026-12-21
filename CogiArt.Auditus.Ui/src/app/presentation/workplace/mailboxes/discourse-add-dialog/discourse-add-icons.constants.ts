// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheck, faCopy } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../../shared/icon-command/command-icons.constants';

export const DISCOURSE_ADD_LINK_ICON_SIZE = 18;

export const DISCOURSE_ADD_ICONS = {
  copy: faCopy,
  copied: faCheck,
  checkAgain: COMMAND_ICONS.lookUp,
  restart: COMMAND_ICONS.restart,
} as const;
