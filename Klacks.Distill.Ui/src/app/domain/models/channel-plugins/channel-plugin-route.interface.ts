// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChannelPluginRouteMethod } from './channel-plugin-route-method.type';

export interface ChannelPluginRoute {
  readonly name: string;
  readonly method: ChannelPluginRouteMethod;
  readonly host: string;
  readonly path: string;
  readonly reason: string | null;
}
