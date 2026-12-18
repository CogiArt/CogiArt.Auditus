// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the hint under the choice of the recognition model while the chosen one is not installed yet: it is being loaded,
 * the loading failed and Distill tries again, only the speech service's admin key can load it, or the service refused it; until then
 * Distill listens with Parakeet. When Parakeet itself is the missing one,
 * nothing can stand in for it, so the general hint of the speech models applies. Null when the model is there or the state unknown.
 * @param chosen - The chosen recognition model
 * @param state - Where the installation of the chosen model stands; null before the first answer
 */
import { RecognitionModelKeys, SpeechModelKeys } from '../constants/speech-error-keys.constants';
import { RecognitionModel, SpeechModelInstallState } from '../constants/speech.constants';
import { RecognitionModelId } from '../models/speech/recognition-model.type';
import { SpeechModelInstallStateName } from '../models/speech/speech-model-install-state.type';

const KEY_NAMES: Readonly<Partial<Record<SpeechModelInstallStateName, keyof typeof SpeechModelKeys>>> = {
  [SpeechModelInstallState.INSTALLING]: 'INSTALLING',
  [SpeechModelInstallState.FAILED_WILL_RETRY]: 'RETRYING',
  [SpeechModelInstallState.NEEDS_ADMIN_KEY]: 'NEEDS_ADMIN_KEY',
  [SpeechModelInstallState.REFUSED]: 'REFUSED',
};

export function recognitionModelHintKey(chosen: RecognitionModelId, state: SpeechModelInstallStateName | null): string | null {
  const name = state === null ? undefined : KEY_NAMES[state];
  if (!name) {
    return null;
  }
  return chosen === RecognitionModel.PARAKEET ? SpeechModelKeys[name] : RecognitionModelKeys[name];
}
