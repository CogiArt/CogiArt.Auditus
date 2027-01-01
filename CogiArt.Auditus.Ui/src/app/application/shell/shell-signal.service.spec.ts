// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcKeepPageService } from '@cogiart/common/core';
import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { ShellSignalService } from './shell-signal.service';

const MARKER = '__KC_SHELL__';

describe('ShellSignalService', () => {
  const create = (marker: object | undefined, pathname = '/bar') => {
    const assign = vi.fn();
    const view = { location: { assign, pathname }, [MARKER]: marker };
    TestBed.configureTestingModule({ providers: [{ provide: DOCUMENT, useValue: { defaultView: view, addEventListener: () => undefined, removeEventListener: () => undefined } }] });
    return { signals: TestBed.inject(ShellSignalService), assign };
  };

  it('does not let a signal to the shell ask about unsaved input', () => {
    const { signals, assign } = create({ contract: 1 });
    const keptPage = TestBed.inject(KcKeepPageService);
    let kept = false;
    assign.mockImplementation(() => (kept = keptPage.consume()));

    signals.close();

    expect(kept).toBe(true);
  });

  it('sends the signals of the bar and the panel inside the client shell', () => {
    const { signals, assign } = create({ contract: 1 });

    signals.ready();
    signals.sent('0b0f3c1e-9d4a-4c55-8f0a-2a9d4f0b7a11');
    signals.escape();
    signals.close();
    signals.login();
    signals.toggleConversation();
    signals.openSettings();
    signals.drag();
    signals.closePanel();

    expect(assign.mock.calls.map(([url]) => url)).toEqual([
      '/bar/__ready?contract=1',
      '/bar/__sent?orderId=0b0f3c1e-9d4a-4c55-8f0a-2a9d4f0b7a11',
      '/bar/__escape',
      '/bar/__close',
      '/bar/__login',
      '/bar/__toggle-answer',
      '/bar/__settings',
      '/bar/__drag',
      '/panel/__close',
    ]);
  });

  it('sends nothing in a plain browser', () => {
    const { signals, assign } = create(undefined);

    signals.ready();
    signals.escape();
    signals.openSettings();
    signals.closePanel();

    expect(assign).not.toHaveBeenCalled();
  });
});
