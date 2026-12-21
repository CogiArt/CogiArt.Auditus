// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faSpinner } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../shared/icon-command/command-icons.constants';

export const RUN_ICONS = {
  running: faSpinner,
  readAgain: COMMAND_ICONS.lookUp,
} as const;
