// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Stands in for the BroadcastChannel of the browser in specs: ports of the same name hear each other (never themselves) at once,
 * with a structured clone like the real channel.
 * @param opened - The names of the channels opened so far
 */
import { BroadcastPort } from '../infrastructure/broadcast/broadcast-port.interface';

export class FakeBroadcast {
  readonly opened: string[] = [];
  readonly posted: unknown[] = [];
  private readonly ports: { name: string; port: BroadcastPort }[] = [];

  readonly open = (name: string): BroadcastPort => {
    const port: BroadcastPort = {
      onmessage: null,
      postMessage: (message: unknown) => this.deliver(name, port, message),
      close: () => undefined,
    };
    this.opened.push(name);
    this.ports.push({ name, port });
    return port;
  };

  private deliver(name: string, from: BroadcastPort, message: unknown): void {
    this.posted.push(message);
    for (const entry of this.ports) {
      if (entry.name === name && entry.port !== from) {
        entry.port.onmessage?.({ data: structuredClone(message) } as MessageEvent<unknown>);
      }
    }
  }
}
