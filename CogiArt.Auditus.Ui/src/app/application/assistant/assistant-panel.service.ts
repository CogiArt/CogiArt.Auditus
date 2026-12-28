// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the panel of the client shell does besides showing the turn: it hides itself through the shell and tells the input bar, so
 * the bar's conversation command offers "show" again. The bar asks the panel to hide with requestClose (its
 * session ended). In a plain browser it does nothing. In the chat window of a page of several apps it only tells the bar that the
 * conversation is shown there (again whenever a bar reports its state, so one that starts later knows too) and that it went.
 * @param closeRequests - The bar asks the panel to hide
 */
import { inject, Injectable } from '@angular/core';
import { filter, Observable, Subscription } from 'rxjs';
import { AssistantBridgeMessageType } from '../../domain/constants/assistant-bridge.constants';
import { AssistantBridgeChannel } from '../../infrastructure/broadcast/assistant-bridge.channel';
import { ShellSignalService } from '../shell/shell-signal.service';
import { ShellWindowService } from '../shell/shell-window.service';

@Injectable({ providedIn: 'root' })
export class AssistantPanelService {
  private readonly channel = inject(AssistantBridgeChannel);
  private readonly shell = inject(ShellSignalService);
  private readonly shellWindow = inject(ShellWindowService);

  readonly closeRequests: Observable<unknown> = this.channel.messages.pipe(
    filter((message) => message.type === AssistantBridgeMessageType.CLOSE_PANEL),
  );

  requestClose(): void {
    if (!this.shellWindow.hosted) return;
    this.channel.connect();
    this.channel.post({ type: AssistantBridgeMessageType.CLOSE_PANEL });
  }

  announceWindow(): Subscription {
    const shown = (): void => this.channel.post({ type: AssistantBridgeMessageType.PANEL_SHOWN });
    shown();
    return this.channel.messages.pipe(filter((message) => message.type === AssistantBridgeMessageType.STATE)).subscribe(shown);
  }

  windowGone(): void {
    this.channel.post({ type: AssistantBridgeMessageType.PANEL_CLOSED });
  }

  close(): void {
    if (!this.shellWindow.hosted) return;
    this.channel.post({ type: AssistantBridgeMessageType.PANEL_CLOSED });
    this.shell.closePanel();
  }
}
