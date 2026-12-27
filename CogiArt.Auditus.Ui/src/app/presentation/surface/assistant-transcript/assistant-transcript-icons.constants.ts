// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCircleInfo, faVolumeHigh, faVolumeXmark } from '@fortawesome/free-solid-svg-icons';

export const ASSISTANT_TRANSCRIPT_ICONS = {
  withoutLookup: faCircleInfo,
  speak: faVolumeHigh,
  stopSpeaking: faVolumeXmark,
} as const;
