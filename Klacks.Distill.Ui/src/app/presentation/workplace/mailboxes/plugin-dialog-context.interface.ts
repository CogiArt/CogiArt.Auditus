// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Injector } from '@angular/core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { ChannelPluginSummary } from '../../../domain/models/channel-plugins/channel-plugin-summary.interface';

export interface PluginDialogContext {
  readonly modal: NgbModal;
  readonly injector: Injector;
  readonly plugins: () => readonly ChannelPluginSummary[];
  readonly renewed: (accountId: string) => void;
  readonly dismissed: () => void;
}
