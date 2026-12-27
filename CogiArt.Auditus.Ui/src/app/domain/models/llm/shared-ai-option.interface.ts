// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface SharedAiOption {
  readonly providerId: string;
  readonly providerName: string;
  readonly address: string;
  readonly modelId: string;
  readonly modelName: string;
  readonly apiModelId: string;
}
