// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Stands in for the microphone of CogiArt.Common (AudioCaptureService) in component specs, so the real speech input of the library
 * runs its whole round without a real microphone: a recording starts at once (a spec makes one start fail with
 * start.mockResolvedValueOnce), its stop gives one second of a quiet tone, and the level callback it was started with can be driven.
 * @param opening - Makes the next starts wait until the returned function is called (the microphone permission is being asked)
 * @param lit - Feeds the level callback of the running recording with the given number of lit bars
 */
import { signal } from '@angular/core';
import type { Mock } from 'vitest';

const SAMPLE_RATE = 16000;
const TONE_LEVEL = 0.2;
const OPEN_SESSION = 1;

export interface FakeAudioCapture {
  readonly muted: ReturnType<typeof signal<boolean>>;
  readonly session: ReturnType<typeof signal<number | null>>;
  readonly start: Mock<(deviceId: string | null, level: (bars: number) => void) => Promise<string>>;
  readonly stop: Mock<() => { samples: Float32Array; sampleRate: number }>;
  readonly release: Mock<() => void>;
  readonly busy: Mock<() => boolean>;
  readonly keepAll: Mock<(maxSeconds: number) => void>;
  readonly lit: (bars: number) => void;
  readonly opening: () => () => void;
}

export const fakeAudioCapture = (): FakeAudioCapture => {
  const session = signal<number | null>(null);
  let onLevel: (bars: number) => void = () => undefined;
  let gate: Promise<void> | null = null;
  const capture: FakeAudioCapture = {
    muted: signal(false),
    session,
    start: vi.fn(async (_deviceId: string | null, level: (bars: number) => void) => {
      onLevel = level;
      if (gate !== null) await gate;
      session.set(OPEN_SESSION);
      return 'started';
    }),
    stop: vi.fn(() => {
      session.set(null);
      return { samples: new Float32Array(SAMPLE_RATE).fill(TONE_LEVEL), sampleRate: SAMPLE_RATE };
    }),
    release: vi.fn(() => session.set(null)),
    busy: vi.fn(() => session() !== null),
    keepAll: vi.fn(),
    lit: (bars) => onLevel(bars),
    opening: () => {
      let letGo: () => void = () => undefined;
      gate = new Promise<void>((resolve) => (letGo = resolve));
      return () => {
        gate = null;
        letGo();
      };
    },
  };
  return capture;
};
