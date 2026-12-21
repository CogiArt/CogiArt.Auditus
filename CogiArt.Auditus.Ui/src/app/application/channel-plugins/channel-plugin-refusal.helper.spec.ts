// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { accountsInUse, hasRefusalReason, refusalReasonKey, refusedField } from './channel-plugin-refusal.helper';

const refused = (error: unknown, status = 400): HttpErrorResponse => new HttpErrorResponse({ error, status });

describe('channel plugin refusals', () => {
  it.each([
    ['notZip', 'channel-plugins.refusal.not-zip'],
    ['signatureInvalid', 'channel-plugins.refusal.signature-invalid'],
    ['hashMismatch', 'channel-plugins.refusal.hash-mismatch'],
    ['fieldInUse', 'channel-plugins.refusal.field-in-use'],
    ['scriptInvalid', 'channel-plugins.refusal.script-invalid'],
  ])('turns the reason %s into its text key', (reason, key) => {
    expect(refusalReasonKey(refused({ reason }))).toBe(key);
    expect(hasRefusalReason(refused({ reason }))).toBe(true);
  });

  it('gives the general refusal for an unknown, missing or inherited reason and never the reason itself', () => {
    expect(refusalReasonKey(refused({ reason: 'brandNew' }))).toBe('channel-plugins.refusal.unknown');
    expect(refusalReasonKey(refused({ reason: 'toString' }))).toBe('channel-plugins.refusal.unknown');
    expect(refusalReasonKey(refused(null))).toBe('channel-plugins.refusal.unknown');
    expect(refusalReasonKey(new Error('x'))).toBe('channel-plugins.refusal.unknown');
    expect(hasRefusalReason(refused({}))).toBe(false);
  });

  it('reads the account count of a refused delete only when it is a whole number', () => {
    expect(accountsInUse(refused({ accounts: 3 }, 409))).toBe(3);
    expect(accountsInUse(refused({ accounts: '3' }, 409))).toBeNull();
    expect(accountsInUse(refused({ accounts: -1 }, 409))).toBeNull();
    expect(accountsInUse(refused({ accounts: 1.5 }, 409))).toBeNull();
  });

  it('reads the field a refused account request names', () => {
    expect(refusedField(refused({ field: 'server' }))).toBe('server');
    expect(refusedField(refused({ field: '' }))).toBeNull();
    expect(refusedField(refused({ field: 7 }))).toBeNull();
  });
});
