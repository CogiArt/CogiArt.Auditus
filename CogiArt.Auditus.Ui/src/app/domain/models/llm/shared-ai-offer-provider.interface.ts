// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SharedAiOfferModel } from './shared-ai-offer-model.interface';

export interface SharedAiOfferProvider {
  readonly providerId: string;
  readonly providerName: string;
  readonly address: string | null;
  readonly usable: boolean;
  readonly models: readonly SharedAiOfferModel[];
}
