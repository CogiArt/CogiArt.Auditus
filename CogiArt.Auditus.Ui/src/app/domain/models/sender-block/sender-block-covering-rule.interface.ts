// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SenderBlockScope } from './sender-block-scope.type';

export interface SenderBlockCoveringRule {
  readonly scope: SenderBlockScope;
  readonly sender: string;
  readonly subjectPhrase: string | null;
}
