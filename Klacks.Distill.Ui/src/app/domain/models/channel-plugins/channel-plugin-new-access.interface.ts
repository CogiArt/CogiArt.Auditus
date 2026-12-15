// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface ChannelPluginNewAccess {
  readonly hosts: readonly string[];
  readonly postRoutes: readonly string[];
  readonly secretRoutes: readonly string[];
  readonly widenedRoutes?: readonly string[] | null;
}
