// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the settings show of the channel vault: whether a vault password was set, how many logins are stored, the shown names of
 * their services (sorted, each once) and the paired browsers (newest first, disconnected ones included). Nothing in it is secret.
 * @param initialized - True once a browser set a vault password
 * @param entryCount - How many logins are stored
 * @param serviceNames - The shown names of the services with a stored login
 * @param devices - The paired browsers
 */
import { VaultDeviceSummary } from './vault-device-summary.interface';

export interface VaultOverview {
  readonly initialized: boolean;
  readonly entryCount: number;
  readonly serviceNames: readonly string[];
  readonly devices: readonly VaultDeviceSummary[];
}
