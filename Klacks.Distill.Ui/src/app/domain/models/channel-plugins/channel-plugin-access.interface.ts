// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChannelPluginRoute } from './channel-plugin-route.interface';

export interface ChannelPluginAccess {
  readonly hosts: readonly string[];
  readonly routes: readonly ChannelPluginRoute[];
}
