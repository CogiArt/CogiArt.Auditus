// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The signals of the input bar and the panel to the client shell: a real navigation of the page to a reserved same-origin path,
 * which the shell cancels and turns into an action. Nothing is sent outside a shell window, because there the navigation would
 * really happen.
 */
import { KcKeepPageService } from '@cogiart/common/core';
import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';
import {
  BAR_CLOSE_URL,
  BAR_CONTRACT_PARAMETER,
  BAR_CONTRACT_VALUE,
  BAR_DRAG_URL,
  BAR_ESCAPE_URL,
  BAR_LOGIN_URL,
  BAR_ORDER_PARAMETER,
  BAR_READY_URL,
  BAR_SENT_URL,
  BAR_SETTINGS_URL,
  BAR_TOGGLE_ANSWER_URL,
} from '../../domain/constants/bar-signal.constants';
import { PANEL_CLOSE_URL } from '../../domain/constants/panel-signal.constants';
import { ShellWindowService } from './shell-window.service';

@Injectable({ providedIn: 'root' })
export class ShellSignalService {
  private readonly document = inject(DOCUMENT);
  private readonly shellWindow = inject(ShellWindowService);
  private readonly keptPage = inject(KcKeepPageService);

  ready(): void {
    this.send(BAR_READY_URL, { [BAR_CONTRACT_PARAMETER]: BAR_CONTRACT_VALUE });
  }

  sent(questionId: string): void {
    this.send(BAR_SENT_URL, { [BAR_ORDER_PARAMETER]: questionId });
  }

  close(): void {
    this.send(BAR_CLOSE_URL);
  }

  escape(): void {
    this.send(BAR_ESCAPE_URL);
  }

  login(): void {
    this.send(BAR_LOGIN_URL);
  }

  toggleConversation(): void {
    this.send(BAR_TOGGLE_ANSWER_URL);
  }

  openSettings(): void {
    this.send(BAR_SETTINGS_URL);
  }

  drag(): void {
    this.send(BAR_DRAG_URL);
  }

  closePanel(): void {
    this.send(PANEL_CLOSE_URL);
  }

  private send(path: string, query?: Readonly<Record<string, string>>): void {
    if (!this.shellWindow.hosted) return;
    const url = query === undefined ? path : `${path}?${new URLSearchParams(query).toString()}`;
    this.keptPage.run(() => this.document.defaultView?.location.assign(url));
  }
}
