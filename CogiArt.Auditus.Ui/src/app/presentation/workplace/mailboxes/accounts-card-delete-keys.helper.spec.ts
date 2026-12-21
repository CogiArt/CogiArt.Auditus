// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SourceKind } from '../../../domain/models/mailboxes/source-kind.type';
import { dashboardAccount } from '../../../testing/dashboard.testing';
import { accountDeleteKeys } from './accounts-card-delete-keys.helper';

describe('accountDeleteKeys', () => {
  it('names the texts of a plugin account', () => {
    expect(accountDeleteKeys(dashboardAccount({ kind: 'Plugin' }))).toEqual(['mailboxes.delete.title-plugin', 'mailboxes.delete.message-plugin']);
  });

  it.each(['constructor', 'valueOf', 'toString'])('falls back to the general texts for an unknown kind such as %s', (kind) => {
    expect(accountDeleteKeys(dashboardAccount({ kind: kind as SourceKind }))).toEqual(['mailboxes.delete.confirm', 'mailboxes.delete.message-unknown']);
  });
});
