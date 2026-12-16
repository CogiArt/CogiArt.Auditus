// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells which paired browsers of the vault overview are active (not revoked), which browser became active since an earlier look (the
 * sign that a pairing code was just used), the browser line of a paired browser (the name the extension sent, the operating system
 * and the architecture it reported, as far as known), the name the list shows (the owner's label, else the browser line), whether the label only
 * repeats the browser line (the proposed name left unchanged) and the label the owner typed, trimmed, or null when it is empty or too long.
 * @param overview - The vault overview as the API answered it
 * @param activeBefore - The ids of the browsers that were active at the earlier look
 * @param device - One paired browser
 * @param typed - The label as the owner typed it
 */
import { VAULT_DEVICE_LABEL_MAX_LENGTH, VAULT_DEVICE_OS_NAMES, VAULT_DEVICE_PLATFORM_SEPARATOR } from '../constants/vault-device.constants';
import { VaultDeviceSummary } from '../models/vault/vault-device-summary.interface';
import { VaultOverview } from '../models/vault/vault-overview.interface';

export function activeVaultDeviceIds(overview: VaultOverview): ReadonlySet<string> {
  return new Set(overview.devices.filter((device) => device.revokedUtc === null).map((device) => device.id));
}

export function newlyPairedVaultDevice(overview: VaultOverview, activeBefore: ReadonlySet<string>): VaultDeviceSummary | null {
  return overview.devices.find((device) => device.revokedUtc === null && !activeBefore.has(device.id)) ?? null;
}

export function vaultDevicePlatformLine(device: VaultDeviceSummary): string {
  const os = device.os === null ? null : (VAULT_DEVICE_OS_NAMES.get(device.os) ?? device.os);
  return [device.name, os, device.arch].filter((part): part is string => part !== null).join(VAULT_DEVICE_PLATFORM_SEPARATOR);
}

export function vaultDeviceDisplayName(device: VaultDeviceSummary): string {
  return device.label ?? vaultDevicePlatformLine(device);
}

export function vaultDeviceLabelRepeatsPlatformLine(device: VaultDeviceSummary): boolean {
  return device.label !== null && device.label.trim() === vaultDevicePlatformLine(device);
}

export function vaultDeviceLabelOf(typed: string): string | null {
  const label = typed.trim();
  return label.length === 0 || label.length > VAULT_DEVICE_LABEL_MAX_LENGTH ? null : label;
}
