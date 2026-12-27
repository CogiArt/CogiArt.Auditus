// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SharedAiOfferProvider } from './shared-ai-offer-provider.interface';
import { SharedAiOutcome } from './shared-ai-outcome.type';

export interface SharedAiOffer {
  readonly outcome: SharedAiOutcome;
  readonly providers: readonly SharedAiOfferProvider[];
  readonly onlyAtSource: readonly string[];
}
