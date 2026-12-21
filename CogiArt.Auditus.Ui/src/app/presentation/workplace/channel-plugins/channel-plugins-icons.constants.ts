// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCircleUp, faFileArrowUp, faToggleOff, faToggleOn, faTrash } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../shared/icon-command/command-icons.constants';

export const CHANNEL_PLUGINS_ICONS = {
  install: faFileArrowUp,
  update: faCircleUp,
  enabled: faToggleOn,
  disabled: faToggleOff,
  remove: faTrash,
  reload: COMMAND_ICONS.lookUp,
} as const;
