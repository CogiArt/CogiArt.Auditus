// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The models of an offer that can be taken over, one entry per model of a usable provider with an address.
 * @param offer - The offer as looked at; null before a look
 */
import { SharedAiOffer } from '../models/llm/shared-ai-offer.interface';
import { SharedAiOption } from '../models/llm/shared-ai-option.interface';

export function sharedAiOptions(offer: SharedAiOffer | null): readonly SharedAiOption[] {
  return (offer?.providers ?? []).flatMap(({ providerId, providerName, address, usable, models }) =>
    usable && address !== null ? models.map((model) => ({ ...model, providerId, providerName, address })) : [],
  );
}
