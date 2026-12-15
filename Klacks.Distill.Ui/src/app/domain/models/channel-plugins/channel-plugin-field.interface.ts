// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChannelPluginFieldType } from './channel-plugin-field-type.type';

export interface ChannelPluginField {
  readonly key: string;
  readonly type: ChannelPluginFieldType;
  readonly label: string;
  readonly help: string | null;
  readonly required: boolean;
  readonly maxLength: number | null;
}
