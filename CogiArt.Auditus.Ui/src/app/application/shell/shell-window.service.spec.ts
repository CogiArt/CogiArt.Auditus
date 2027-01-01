// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame';
import { ShellWindowService } from './shell-window.service';

describe('ShellWindowService', () => {
  const create = (marker: unknown, pathname: string): ShellWindowService => {
    const view = { location: { pathname }, __KC_SHELL__: marker };
    TestBed.configureTestingModule({ providers: [{ provide: DOCUMENT, useValue: { defaultView: view, addEventListener: () => undefined, removeEventListener: () => undefined } }] });
    return TestBed.inject(ShellWindowService);
  };

  it.each([
    ['/bar', false],
    ['/panel', true],
    ['/settings', true],
    ['/login', true],
  ])('mirrors the bar in the shell window on %s: %s', (pathname, mirrors) => {
    const window = create({ contract: 1 }, pathname);

    expect(window.hosted).toBe(true);
    expect(window.usesMirror).toBe(mirrors);
  });

  it.each([undefined, 1, {}, { contract: 0 }])('is a plain browser for the marker %j', (marker) => {
    const window = create(marker, '/panel');

    expect(window.hosted).toBe(false);
    expect(window.usesMirror).toBe(false);
  });

  it('mirrors the bar in the chat window of a page of several apps, which is not a shell window', () => {
    TestBed.configureTestingModule({ providers: [{ provide: KC_FRAME_OUTSIDE, useValue: { chat: {} } }] });

    const window = create(undefined, '/auditus/panel');

    expect(window.hosted).toBe(false);
    expect(window.usesMirror).toBe(true);
  });
});
