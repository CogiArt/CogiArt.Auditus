// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The CogiArt.Common providers a spec needs when it uses the speech controllers of the library (the voice, later the microphone of the
 * bar): the given stand-in for the speech routes, so no request leaves the spec. The library configuration is not repeated here, every
 * spec gets it from src/test-providers.ts.
 * @param api - The stand-in of the speech routes
 */
import { Provider } from '@angular/core';
import { DataSpeechService } from '@cogiart/common/speech';
import { FakeSpeechApi } from './fake-speech-api.testing';

export const speechTesting = (api: FakeSpeechApi = new FakeSpeechApi()): Provider[] => [{ provide: DataSpeechService, useValue: api }];