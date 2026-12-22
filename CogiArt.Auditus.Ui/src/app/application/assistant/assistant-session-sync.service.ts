// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps the sign-in of the windows inside the client shell in step: a window that signs in or out tells the others. They never
 * take that word for a session: after "signed in" a window asks the server; "signed out" ends the session of a signed-in window
 * like a refused call (the text window goes to the sign-in page, the bar stays where it is and empties itself, and with it the
 * panel). Outside a shell window it does nothing.
 */
import { DestroyRef, effect, inject, Injectable, Injector, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AssistantBridgeMessageType } from '../../domain/constants/assistant-bridge.constants';
import { SessionState } from '../../domain/models/session/session-state.type';
import { AssistantBridgeChannel } from '../../infrastructure/broadcast/assistant-bridge.channel';
import { SessionExpiryService } from '../session/session-expiry.service';
import { SessionService } from '../session/session.service';
import { ShellWindowService } from '../shell/shell-window.service';

@Injectable({ providedIn: 'root' })
export class AssistantSessionSyncService {
  private readonly channel = inject(AssistantBridgeChannel);
  private readonly session = inject(SessionService);
  private readonly expiry = inject(SessionExpiryService);
  private readonly shellWindow = inject(ShellWindowService);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private previous: SessionState | null = null;

  start(): void {
    if (!this.shellWindow.hosted) return;
    this.channel.connect();
    this.channel.messages.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((message) => {
      if (message.type === AssistantBridgeMessageType.SIGNED_IN && this.session.state() !== 'SignedIn') {
        this.session.refresh().subscribe();
      }
      if (message.type === AssistantBridgeMessageType.SIGNED_OUT && this.session.state() === 'SignedIn') {
        this.previous = 'SignedOut';
        this.expiry.end();
      }
    });
    effect(
      () => {
        const state = this.session.state();
        untracked(() => this.tell(state));
      },
      { injector: this.injector },
    );
  }

  private tell(state: SessionState | null): void {
    const before = this.previous;
    this.previous = state;
    if (state === before) return;
    if (state === 'SignedIn') this.channel.post({ type: AssistantBridgeMessageType.SIGNED_IN });
    if (state === 'SignedOut' && before === 'SignedIn') this.channel.post({ type: AssistantBridgeMessageType.SIGNED_OUT });
  }
}
