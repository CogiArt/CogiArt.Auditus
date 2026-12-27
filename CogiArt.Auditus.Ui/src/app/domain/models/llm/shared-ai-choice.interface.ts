// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SharedAiPause } from './shared-ai-pause.type';

export interface SharedAiChoice {
  readonly providerId: string;
  readonly providerName: string;
  readonly address: string;
  readonly modelId: string;
  readonly modelName: string;
  readonly apiModelId: string;
  readonly pause: SharedAiPause;
}
