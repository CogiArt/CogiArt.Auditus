// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface PluginAccountResult {
  readonly accountId: string;
  readonly displayName: string;
  readonly renewed: boolean;
}
