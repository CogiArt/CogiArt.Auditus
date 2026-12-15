// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChannelPluginAccess } from './channel-plugin-access.interface';
import { ChannelPluginNewAccess } from './channel-plugin-new-access.interface';

export interface ChannelPluginPreview {
  readonly id: string;
  readonly version: string;
  readonly name: string;
  readonly description: string;
  readonly author: string;
  readonly homepage: string | null;
  readonly signed: boolean;
  readonly sha256: string;
  readonly installedVersion: string | null;
  readonly access: ChannelPluginAccess;
  readonly newAccess: ChannelPluginNewAccess | null;
  readonly installedSha256: string | null;
  readonly isDowngrade: boolean;
}
