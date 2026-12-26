// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells what kind of window of the client shell this page is. Read once when created: the shell loads each window on its own path.
 * @param hosted - The page runs in a window of the client shell (marker of KcShellHostService)
 * @param usesMirror - This window shows the bar's turn instead of running its own: hosted and not the input bar, or the chat
 * window of a page of several apps
 */
import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';
import { KcShellHostService } from '@cogiart/common/core';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame';
import { BAR_URL } from '../../domain/constants/app-paths.constants';

@Injectable({ providedIn: 'root' })
export class ShellWindowService {
  private readonly document = inject(DOCUMENT);

  readonly hosted: boolean = inject(KcShellHostService).isHosted();
  private readonly frameChat = inject(KC_FRAME_OUTSIDE, { optional: true })?.chat !== undefined;
  readonly usesMirror: boolean = this.frameChat || (this.hosted && this.document.defaultView?.location.pathname !== BAR_URL);
}
