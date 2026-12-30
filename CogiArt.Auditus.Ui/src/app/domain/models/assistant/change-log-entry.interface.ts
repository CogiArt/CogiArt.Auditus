// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChangeLogValue } from './change-log-value.type';

export interface ChangeLogEntry {
  readonly whatKey: string;
  readonly count: number;
  readonly before: ChangeLogValue | null;
  readonly after: ChangeLogValue | null;
  readonly originKey: string;
  readonly stateKey: string | null;
}
