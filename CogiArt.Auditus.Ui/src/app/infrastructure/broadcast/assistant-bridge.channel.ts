// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The bridge between the windows of Auditus inside the client shell: a same-origin BroadcastChannel (no other origin can read or
 * write it, and a window never hears its own messages). It is opened only on the first post or connect, so a plain browser, where
 * nothing calls them, has no channel. Messages of an unexpected shape are dropped.
 * @param messages - What other windows sent
 */
import { DestroyRef, inject, Injectable } from '@angular/core';
import { Observable, Subject } from 'rxjs';
import { ASSISTANT_BRIDGE_CHANNEL } from '../../domain/constants/assistant-bridge.constants';
import { assistantBridgeMessageOf } from '../../domain/helpers/assistant-bridge-message.helper';
import { AssistantBridgeMessage } from '../../domain/models/assistant-bridge/assistant-bridge-message.type';
import { BROADCAST_PORT_FACTORY } from './broadcast-port-factory.token';
import { BroadcastPort } from './broadcast-port.interface';

@Injectable({ providedIn: 'root' })
export class AssistantBridgeChannel {
  private readonly open = inject(BROADCAST_PORT_FACTORY);
  private readonly received = new Subject<AssistantBridgeMessage>();
  private port: BroadcastPort | null = null;
  private opened = false;

  readonly messages: Observable<AssistantBridgeMessage> = this.received.asObservable();

  constructor() {
    inject(DestroyRef).onDestroy(() => this.port?.close());
  }

  connect(): void {
    if (this.opened) return;
    this.opened = true;
    this.port = this.open(ASSISTANT_BRIDGE_CHANNEL);
    if (this.port === null) return;
    this.port.onmessage = (event) => {
      const message = assistantBridgeMessageOf(event.data);
      if (message !== null) this.received.next(message);
    };
  }

  post(message: AssistantBridgeMessage): void {
    this.connect();
    this.port?.postMessage(message);
  }
}
