// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faAngleRight, faComments, faGripVertical, faRobot, faVolumeXmark } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../shared/icon-command/command-icons.constants';

export const ASSISTANT_BAR_ICONS = {
  grip: faGripVertical,
  robot: faRobot,
  fold: faAngleRight,
  overlay: faComments,
  stopSpeaking: faVolumeXmark,
  original: COMMAND_ICONS.undo,
} as const;
