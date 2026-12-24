// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Says what of the speech input goes to one AI provider, as the key of the note that names its new host: the recordings while
 * the chosen recognition model is this provider's cloud model, the dictated texts while the AI correction is on and the default
 * model is this provider's (AuditusSpeechCorrectionModelResolver asks that model); null when neither, or while speech
 * recognition is off. The provider of a cloud model mirrors CloudSpeechModels of the CogiArt.Common library.
 * @param settings - The stored speech settings
 * @param models - The stored models, of which the default one corrects
 * @param providerId - The provider whose address changes
 */
import { SpeechSettings } from '@cogiart/common/speech/shared/speech-settings.interface';
import { RecognitionModel, SpeechEngine } from '@cogiart/common/speech/shared/speech.constants';
import { LlmModel } from '../../domain/models/llm/llm-model.interface';

export const CLOUD_MODEL_PROVIDERS: Readonly<Partial<Record<string, string>>> = {
  [RecognitionModel.CLOUD_OPENAI]: 'openai',
  [RecognitionModel.CLOUD_MISTRAL]: 'mistral',
  [RecognitionModel.CLOUD_GROQ]: 'groq',
};

export const SPEECH_DESTINATION_KEYS = {
  recordings: 'ai-settings.provider.speech-destination.recordings',
  texts: 'ai-settings.provider.speech-destination.texts',
  both: 'ai-settings.provider.speech-destination.both',
} as const;

export function speechDestinationKey(settings: SpeechSettings, models: readonly LlmModel[], providerId: string): string | null {
  if (settings.engine === SpeechEngine.NONE) return null;
  const recordings = CLOUD_MODEL_PROVIDERS[settings.recognitionModel] === providerId;
  const texts = settings.aiCorrection && models.some((model) => model.isDefault && model.providerId === providerId);
  if (recordings && texts) return SPEECH_DESTINATION_KEYS.both;
  if (recordings) return SPEECH_DESTINATION_KEYS.recordings;
  return texts ? SPEECH_DESTINATION_KEYS.texts : null;
}
