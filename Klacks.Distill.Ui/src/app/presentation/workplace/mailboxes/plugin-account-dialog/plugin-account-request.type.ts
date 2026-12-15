// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChannelPluginSummary } from '../../../../domain/models/channel-plugins/channel-plugin-summary.interface';

export type PluginAccountRequest =
  | { readonly mode: 'new'; readonly plugin: ChannelPluginSummary }
  | { readonly mode: 'renew'; readonly plugin: ChannelPluginSummary; readonly accountId: string; readonly displayName: string };
