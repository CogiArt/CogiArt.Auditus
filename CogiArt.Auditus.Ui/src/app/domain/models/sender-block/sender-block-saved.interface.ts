// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SenderBlockRule } from './sender-block-rule.interface';

export interface SenderBlockSaved {
  readonly rule: SenderBlockRule | null;
  readonly mergedCount: number;
}
