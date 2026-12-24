// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CLOUD_RECOGNITION_MODELS } from '@cogiart/common/speech/shared/speech.constants';
import { CLOUD_MODEL_PROVIDERS } from './speech-destination-key.helper';

describe('speechDestinationKey', () => {
  it('knows the provider of every cloud recognition model of CogiArt.Common', () => {
    expect(Object.keys(CLOUD_MODEL_PROVIDERS).sort()).toEqual(CLOUD_RECOGNITION_MODELS.map((model) => model.id).sort());
  });
});
