// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChannelPluginSummary } from '../../../domain/models/channel-plugins/channel-plugin-summary.interface';
import { AccountDialogContext } from './account-dialog-context.interface';

export interface PluginDialogContext extends AccountDialogContext {
  readonly plugins: () => readonly ChannelPluginSummary[];
}
