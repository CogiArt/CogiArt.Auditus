// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheck } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../../shared/icon-command/command-icons.constants';

export const MICROSOFT_ADVANCED_ICONS = {
  save: faCheck,
  reset: COMMAND_ICONS.undo,
} as const;
