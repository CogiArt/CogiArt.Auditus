// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { StorageKeys } from '../../constants/storage-keys.constants';
import { AssistantBarCollapsedValue } from '../assistant/assistant-bar-collapsed-value.type';
import { AssistantBarOffsetValue } from '../assistant/assistant-bar-offset-value.type';
import { GreetingVariantValue } from './greeting-variant-value.type';
import { SeenUntilTimestamp } from './seen-until-timestamp.type';

export interface PreferenceValues {
  readonly [StorageKeys.NOTES_SEEN_UNTIL]: SeenUntilTimestamp;
  readonly [StorageKeys.ASSISTANT_BAR_OFFSET]: AssistantBarOffsetValue;
  readonly [StorageKeys.ASSISTANT_BAR_COLLAPSED]: AssistantBarCollapsedValue;
  readonly [StorageKeys.GREETING_VARIANT]: GreetingVariantValue;
}
