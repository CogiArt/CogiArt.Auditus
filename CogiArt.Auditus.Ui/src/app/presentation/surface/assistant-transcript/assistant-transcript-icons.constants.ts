// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCircleInfo, faListUl, faTrash, faVolumeHigh, faVolumeXmark, faXmark } from '@fortawesome/free-solid-svg-icons';

export const ASSISTANT_TRANSCRIPT_ICONS = {
  allConversations: faListUl,
  clear: faTrash,
  close: faXmark,
  withoutLookup: faCircleInfo,
  speak: faVolumeHigh,
  stopSpeaking: faVolumeXmark,
} as const;
