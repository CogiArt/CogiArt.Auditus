// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChannelPluginAccess } from './channel-plugin-access.interface';
import { ChannelPluginField } from './channel-plugin-field.interface';

export interface ChannelPluginSummary {
  readonly id: string;
  readonly version: string;
  readonly name: string;
  readonly description: string;
  readonly author: string;
  readonly homepage: string | null;
  readonly openLinkHost: string | null;
  readonly signed: boolean;
  readonly enabled: boolean;
  readonly accounts: number;
  readonly fields: readonly ChannelPluginField[];
  readonly access: ChannelPluginAccess;
}
