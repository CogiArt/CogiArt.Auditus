// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { SettingsScrollKeeper } from './settings-scroll-keeper';

describe('SettingsScrollKeeper', () => {
  let grow: () => void;
  let observing: boolean;
  let realigned: number;
  let content: HTMLElement;
  let keeper: SettingsScrollKeeper;

  beforeEach(() => {
    vi.useFakeTimers();
    observing = false;
    realigned = 0;
    vi.stubGlobal(
      'ResizeObserver',
      class {
        constructor(callback: () => void) {
          grow = () => {
            if (observing) callback();
          };
        }
        observe(): void {
          observing = true;
        }
        disconnect(): void {
          observing = false;
        }
      },
    );
    content = document.createElement('div');
    document.body.appendChild(content);
    keeper = new SettingsScrollKeeper(content, () => realigned++);
    keeper.start();
  });

  afterEach(() => {
    keeper.stop();
    content.remove();
    vi.unstubAllGlobals();
    vi.useRealTimers();
  });

  it('realigns on every later growth of the content, whichever card caused it', () => {
    grow();
    grow();

    expect(realigned).toBe(2);
  });

  it.each(['wheel', 'touchstart', 'keydown', 'pointerdown'])('leaves the page alone once the owner acts (%s)', (name) => {
    content.dispatchEvent(new Event(name, { bubbles: true }));
    grow();

    expect(realigned).toBe(0);
  });

  it('stops by itself after ten seconds', () => {
    vi.advanceTimersByTime(10000);
    grow();

    expect(realigned).toBe(0);
  });
});
