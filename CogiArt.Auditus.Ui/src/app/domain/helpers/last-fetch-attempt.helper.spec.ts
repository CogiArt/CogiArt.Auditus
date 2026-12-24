// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { dashboardAccount } from '../../testing/dashboard.testing';
import { lastFetchAttemptUtc } from './last-fetch-attempt.helper';

describe('lastFetchAttemptUtc', () => {
  it('takes the newest sync time of the accounts, an account with an error included', () => {
    const accounts = [
      dashboardAccount({ lastSyncUtc: '2026-11-28T09:00:00Z' }),
      dashboardAccount({ id: 'a-2', lastSyncUtc: '2026-11-28T11:00:00Z', lastError: 'IOException' }),
      dashboardAccount({ id: 'a-3', lastSyncUtc: null }),
    ];

    expect(lastFetchAttemptUtc(accounts)).toBe('2026-11-28T11:00:00Z');
  });

  it('leaves out linked devices, whose time comes from the live connection', () => {
    const accounts = [
      dashboardAccount({ lastSyncUtc: '2026-11-28T09:00:00Z' }),
      dashboardAccount({ id: 'a-2', kind: 'Signal', authKind: 'LinkedDevice', lastSyncUtc: '2026-11-28T11:00:00Z' }),
    ];

    expect(lastFetchAttemptUtc(accounts)).toBe('2026-11-28T09:00:00Z');
  });

  it('is null without any sync time', () => {
    expect(lastFetchAttemptUtc([])).toBeNull();
    expect(lastFetchAttemptUtc([dashboardAccount({ lastSyncUtc: null })])).toBeNull();
  });
});
