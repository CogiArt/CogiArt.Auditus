// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ASSISTANT_BAR_MICROPHONE_SELECTOR } from '../presentation/surface/assistant-bar/assistant-bar-frame.constants';

/**
 * The selectors of the elements the shared bar frame draws, for the specs of the assistant bar (the frame gives its elements classes, not ids).
 */
export const BAR_FRAME = {
  row: '.kc-bar-row',
  listenStripe: 'kc-bar-role-listen',
  roleIcon: '.kc-bar-role-icon',
  earIcon: 'kc-icon-ear',
  listenIconClass: 'kc-icon-listen',
  grip: '.kc-bar-grip',
  fold: '.kc-bar-fold',
  microphone: ASSISTANT_BAR_MICROPHONE_SELECTOR,
  level: '.kc-bar-level',
  levelBar: '.kc-bar-level-bar',
  uncorrectedMark: '.kc-bar-uncorrected',
  speechMessage: '.kc-bar-speech-message',
  send: '.kc-bar-send',
  stop: '.kc-bar-stop',
  conversation: '.kc-bar-conversation',
} as const;
