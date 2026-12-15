// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface CreatePluginAccountRequest {
  readonly pluginId: string;
  readonly displayName?: string;
  readonly values: Readonly<Record<string, string>>;
}
