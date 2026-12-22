// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Opens the same-origin channel of a name; null where the browser has no BroadcastChannel.
 */
import { InjectionToken } from '@angular/core';
import { BroadcastPort } from './broadcast-port.interface';

export const BROADCAST_PORT_FACTORY = new InjectionToken<(name: string) => BroadcastPort | null>('BROADCAST_PORT_FACTORY', {
  providedIn: 'root',
  factory: () => (name: string) => (typeof BroadcastChannel === 'undefined' ? null : new BroadcastChannel(name)),
});
