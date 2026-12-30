// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SharedAiChoice } from './shared-ai-choice.interface';

export interface SharedAiStatus {
  readonly paired: boolean;
  readonly locked: boolean;
  readonly connectedApps: boolean;
  readonly choice: SharedAiChoice | null;
  readonly voiceAtHouse: boolean;
}
