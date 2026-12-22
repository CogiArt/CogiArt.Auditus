// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faRightToBracket, faVolumeXmark } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../shared/icon-command/command-icons.constants';

export const BAR_ICONS = {
  signIn: faRightToBracket,
  retry: COMMAND_ICONS.lookUp,
  original: COMMAND_ICONS.undo,
  stopSpeaking: faVolumeXmark,
} as const;
