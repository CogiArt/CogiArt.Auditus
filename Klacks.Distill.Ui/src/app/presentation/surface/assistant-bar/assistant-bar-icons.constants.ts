// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faRobot, faVolumeXmark } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../shared/icon-command/command-icons.constants';

export const ASSISTANT_BAR_ICONS = {
  robot: faRobot,
  stopSpeaking: faVolumeXmark,
  original: COMMAND_ICONS.undo,
} as const;
