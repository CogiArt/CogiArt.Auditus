// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { SessionState } from '../../domain/models/session/session-state.type';
import { BROADCAST_PORT_FACTORY } from '../../infrastructure/broadcast/broadcast-port-factory.token';
import { FakeBroadcast } from '../../testing/fake-broadcast.testing';
import { SessionExpiryService } from '../session/session-expiry.service';
import { SessionService } from '../session/session.service';
import { ShellWindowService } from '../shell/shell-window.service';
import { AssistantSessionSyncService } from './assistant-session-sync.service';

describe('AssistantSessionSyncService', () => {
  let bus: FakeBroadcast;
  let state: ReturnType<typeof signal<SessionState | null>>;
  let refresh: ReturnType<typeof vi.fn>;
  let end: ReturnType<typeof vi.fn>;

  const start = (hosted = true): void => {
    bus = new FakeBroadcast();
    state = signal<SessionState | null>(null);
    refresh = vi.fn(() => of('SignedIn'));
    end = vi.fn(() => state.set('SignedOut'));
    TestBed.configureTestingModule({
      providers: [
        { provide: BROADCAST_PORT_FACTORY, useValue: bus.open },
        { provide: ShellWindowService, useValue: { hosted } },
        { provide: SessionService, useValue: { state, refresh } },
        { provide: SessionExpiryService, useValue: { end } },
      ],
    });
    TestBed.inject(AssistantSessionSyncService).start();
    TestBed.tick();
  };

  const set = (next: SessionState): void => {
    state.set(next);
    TestBed.tick();
  };

  const tell = (type: string): void => {
    bus.open('auditus-assistant').postMessage({ type });
    TestBed.tick();
  };

  it('tells the other windows about a sign-in and a sign-out', () => {
    start();

    set('SignedIn');
    set('SignedOut');

    expect(bus.posted).toEqual([{ type: 'signed-in' }, { type: 'signed-out' }]);
  });

  it('says nothing for a window that starts without a session', () => {
    start();

    set('SignedOut');

    expect(bus.posted).toEqual([]);
  });

  it('asks the server after "signed in" and never takes the message for a session', () => {
    start();

    tell('signed-in');

    expect(refresh).toHaveBeenCalledOnce();
    expect(state()).toBeNull();
  });

  it('ends the session after "signed out", once, without answering with another message', () => {
    start();
    set('SignedIn');
    bus.posted.length = 0;

    tell('signed-out');
    tell('signed-out');

    expect(end).toHaveBeenCalledOnce();
    expect(bus.posted).toEqual([{ type: 'signed-out' }, { type: 'signed-out' }]);
  });

  it('leaves a window without a session where it is', () => {
    start();

    tell('signed-out');

    expect(end).not.toHaveBeenCalled();
  });

  it('opens no channel outside the client shell', () => {
    start(false);

    set('SignedIn');

    expect(bus.opened).toEqual([]);
  });
});
