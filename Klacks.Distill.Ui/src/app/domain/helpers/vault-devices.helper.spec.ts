// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { vaultDeviceOf, vaultOverviewOf } from '../../testing/vault.testing';
import {
  activeVaultDeviceIds,
  newlyPairedVaultDevice,
  vaultDeviceDisplayName,
  vaultDeviceLabelOf,
  vaultDeviceLabelRepeatsPlatformLine,
  vaultDevicePlatformLine,
} from './vault-devices.helper';

describe('vault devices helper', () => {
  const active = vaultDeviceOf();
  const revoked = vaultDeviceOf({ id: 'device-3', revokedUtc: '2026-12-05T08:00:00Z' });
  const fresh = vaultDeviceOf({ id: 'device-4', name: 'Edge at home' });

  it('counts only browsers that are not revoked as active', () => {
    expect([...activeVaultDeviceIds(vaultOverviewOf({ devices: [active, revoked] }))]).toEqual(['device-1']);
  });

  it('finds the browser that became active since the earlier look, and none when nothing new is active', () => {
    const before = new Set(['device-1']);

    expect(newlyPairedVaultDevice(vaultOverviewOf({ devices: [active, revoked, fresh] }), before)).toEqual(fresh);
    expect(newlyPairedVaultDevice(vaultOverviewOf({ devices: [active, revoked] }), before)).toBeNull();
  });

  it('builds the browser line from what is known, with the shown name of the operating system', () => {
    expect(vaultDevicePlatformLine(vaultDeviceOf({ name: 'Edge', os: 'win', arch: 'arm64' }))).toBe('Edge · Windows · arm64');
    expect(vaultDevicePlatformLine(vaultDeviceOf({ name: 'Chrome', os: 'mac', arch: null }))).toBe('Chrome · macOS');
    expect(vaultDevicePlatformLine(vaultDeviceOf({ name: 'MS Edge' }))).toBe('MS Edge');
  });

  it('shows the label when there is one, else the browser line', () => {
    expect(vaultDeviceDisplayName(vaultDeviceOf({ name: 'Edge', label: 'PC 2', os: 'win' }))).toBe('PC 2');
    expect(vaultDeviceDisplayName(vaultDeviceOf({ name: 'Edge', os: 'linux', arch: 'x86-64' }))).toBe('Edge · Linux · x86-64');
  });

  it('tells a label that only repeats the browser line from a real name', () => {
    const line = { name: 'Opera', os: 'win', arch: 'arm64' };
    expect(vaultDeviceLabelRepeatsPlatformLine(vaultDeviceOf({ ...line, label: 'Opera · Windows · arm64' }))).toBe(true);
    expect(vaultDeviceLabelRepeatsPlatformLine(vaultDeviceOf({ ...line, label: ' Opera · Windows · arm64 ' }))).toBe(true);
    expect(vaultDeviceLabelRepeatsPlatformLine(vaultDeviceOf({ ...line, label: 'Dev-PC' }))).toBe(false);
    expect(vaultDeviceLabelRepeatsPlatformLine(vaultDeviceOf({ ...line, label: null }))).toBe(false);
  });

  it('trims a typed label and refuses an empty one or one longer than the limit', () => {
    expect(vaultDeviceLabelOf('  Dev-PC  ')).toBe('Dev-PC');
    expect(vaultDeviceLabelOf('   ')).toBeNull();
    expect(vaultDeviceLabelOf('x'.repeat(41))).toBeNull();
    expect(vaultDeviceLabelOf('x'.repeat(40))).toBe('x'.repeat(40));
  });
});
