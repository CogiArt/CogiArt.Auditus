// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface AssistantActionLogItem {
  readonly id: string;
  readonly createdUtc: string;
  readonly kind: string;
  readonly origin: string;
  readonly outcome: string;
  readonly targetCount: number;
  readonly beforeValue: string | null;
  readonly afterValue: string | null;
  readonly undone: boolean;
}
