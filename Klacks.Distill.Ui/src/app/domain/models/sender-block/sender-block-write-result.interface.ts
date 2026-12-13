// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SenderBlockCoveringRule } from './sender-block-covering-rule.interface';

export interface SenderBlockWriteResult {
  readonly subjectErrorKey: string | null;
  readonly senderErrorKey: string | null;
  readonly errorKey: string | null;
  readonly coveringRule: SenderBlockCoveringRule | null;
  readonly mergedCount: number;
  readonly sessionEnded: boolean;
}
