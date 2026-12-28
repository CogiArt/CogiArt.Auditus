// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { assistantBridgeMessageOf } from './assistant-bridge-message.helper';

const CARD = {
  pendingId: 'p1',
  logId: null,
  kind: 'DailyTokenLimit',
  state: 'pending',
  count: 0,
  notes: [],
  value: '0',
  before: null,
  canUndo: false,
};
const LINE = { key: 'local-1', role: 'Assistant', content: '', createdUtc: '2026-12-22T08:00:00.000Z', action: CARD };
const SETTINGS = { type: 'settings-changed', theme: 'dark', language: 'de', talkMode: true, bargeIn: false, pauseMs: 1500 };
const STATE = { running: false, currentSkill: null, errorCode: null, clearing: false, actionBusy: false, barVisible: true, speechFailureKey: null };

describe('assistantBridgeMessageOf', () => {
  it.each([
    { type: 'hello' },
    { type: 'signed-in' },
    { type: 'signed-out' },
    { type: 'panel-shown' },
    { type: 'panel-closed' },
    { type: 'close-panel' },
    SETTINGS,
    { type: 'settings-changed' },
    { type: 'settings-changed', theme: 'dark' },
    { type: 'command', command: 'notification-help' },
    { type: 'state', state: STATE },
    { type: 'lines', replace: true, lines: [LINE] },
    { type: 'command', command: 'stop' },
    { type: 'command', command: 'setup-help' },
    { type: 'command', command: 'confirm', key: 'local-1', pendingId: 'p1' },
    { type: 'command', command: 'undo', key: 'local-1', logId: 'l1' },
  ])('reads $type', (message) => {
    expect(assistantBridgeMessageOf(message)).toEqual(message);
  });

  it.each([
    null,
    'hello',
    [],
    {},
    { type: 'unknown' },
    { type: 'state' },
    { type: 'state', state: { ...STATE, speechFailureKey: 1 } },
    { ...SETTINGS, theme: 1 },
    { ...SETTINGS, language: null },
    { ...SETTINGS, bargeIn: 0 },
    { ...SETTINGS, talkMode: 'on' },
    { ...SETTINGS, pauseMs: '1500' },
    { type: 'state', state: { ...STATE, running: 'no' } },
    { type: 'lines', replace: true, lines: {} },
    { type: 'lines', replace: true, lines: [{ ...LINE, role: 'System' }] },
    { type: 'lines', replace: true, lines: [{ ...LINE, action: { ...CARD, notes: [1] } }] },
    { type: 'command' },
    { type: 'command', command: 'send' },
    { type: 'command', command: 'confirm', key: 'local-1' },
    { type: 'command', command: 'confirm', key: 'local-1', pendingId: '' },
    { type: 'command', command: 'undo', key: 'local-1', pendingId: 'p1' },
  ])('ignores %j', (data) => {
    expect(assistantBridgeMessageOf(data)).toBeNull();
  });
});
