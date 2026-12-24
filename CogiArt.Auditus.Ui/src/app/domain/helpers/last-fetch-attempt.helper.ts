// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The newest time a pass read an account, from the accounts' stored sync times, so it survives a restart. It is an attempt,
 * not a success: the time is written after a read without new messages and after a failed one too. Linked devices are left
 * out: their time comes from the live connection, not from a pass.
 * @param accounts - The source accounts
 */
import { SourceAccountSummary } from '../models/mailboxes/source-account-summary.interface';
import { parseTimestamp } from './date-format.helper';
import { isLinkedDeviceKind } from './linked-device-network.helper';

export function lastFetchAttemptUtc(accounts: readonly SourceAccountSummary[]): string | null {
  let newestUtc: string | null = null;
  let newestMs = Number.NEGATIVE_INFINITY;
  for (const account of accounts) {
    if (isLinkedDeviceKind(account.kind)) continue;
    const time = parseTimestamp(account.lastSyncUtc)?.getTime();
    if (time === undefined || time <= newestMs) continue;
    newestMs = time;
    newestUtc = account.lastSyncUtc;
  }
  return newestUtc;
}
