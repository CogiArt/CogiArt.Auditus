// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChannelPluginRoute } from './channel-plugin-route.interface';

export interface ChannelPluginNewAccess {
  readonly hosts: readonly string[];
  readonly postRoutes: readonly ChannelPluginRoute[];
  readonly secretRoutes: readonly string[];
}
