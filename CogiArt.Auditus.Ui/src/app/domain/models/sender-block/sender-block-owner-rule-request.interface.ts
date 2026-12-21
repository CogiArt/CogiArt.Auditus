// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface SenderBlockOwnerRuleRequest {
  readonly sender: string;
  readonly subjectPhrase: string | null;
  readonly wholeDomain: boolean;
}
