// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells what kind of window of the client shell this page is. Read once when created: the shell loads each window on its own path.
 * @param hosted - The page runs in a window of the client shell (marker of KcShellHostService)
 * @param usesMirror - Hosted and not the input bar: this window shows the bar's turn instead of running its own
 */
import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';
import { KcShellHostService } from '@cogiart/common/core';
import { BAR_URL } from '../../domain/constants/app-paths.constants';

@Injectable({ providedIn: 'root' })
export class ShellWindowService {
  private readonly document = inject(DOCUMENT);

  readonly hosted: boolean = inject(KcShellHostService).isHosted();
  readonly usesMirror: boolean = this.hosted && this.document.defaultView?.location.pathname !== BAR_URL;
}
