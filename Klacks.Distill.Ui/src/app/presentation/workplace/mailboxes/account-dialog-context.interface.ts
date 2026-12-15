// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Injector } from '@angular/core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';

export interface AccountDialogContext {
  readonly modal: NgbModal;
  readonly injector: Injector;
  readonly renewed: (accountId: string) => void;
  readonly added: () => void;
  readonly dismissed: () => void;
}
