// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Stands in for the speech routes of CogiArt.Common (DataSpeechService) in specs: the status it answers can be set, and each
 * transcription waits on a subject the spec completes (or fails). The voice is not ready unless a spec sets voiceValue; every
 * synthesis is recorded and answers "nothing to speak", so no audio is ever played in a spec.
 * @param settingsValue - What settings() answers
 * @param statusValue - What status() answers
 * @param voiceValue - What voiceStatus() answers
 * @param syntheses - The text and language of every synthesis asked for
 * @param transcriptions - The language, the correction wish and the answer subject of every transcription asked for
 */
import { Observable, of, Subject } from 'rxjs';
import { SpeechSettings, SpeechStatus, TranscriptionResult, VoiceStatus } from '@cogiart/common/speech';
import { UiLanguage } from '@cogiart/common/core';

export const READY_SPEECH: SpeechStatus = { engine: 'LocalStt', ready: true, reason: null, chosenModel: 'Ready' };
export const UNREADY_SPEECH: SpeechStatus = { engine: 'LocalStt', ready: false, reason: 'Unreachable', chosenModel: 'NotNeeded' };
export const UNREADY_VOICE: VoiceStatus = { ready: false, reason: 'Unreachable', spokenReplies: true, replyVoice: 'supertonic:F1', models: 'NotNeeded' };

export const LOCAL_SPEECH_SETTINGS: SpeechSettings = {
  engine: 'LocalStt',
  spokenReplies: true,
  replyVoice: 'supertonic:F1',
  aiCorrection: false,
  cleanup: false,
  cleanupService: 'NotConfigured',
  cleanupOftenSlow: false,
  recognitionModel: 'parakeet-tdt-0.6b-v3-int8',
  usableCloudModels: [],
};

export class FakeSpeechApi {
  settingsValue: SpeechSettings = LOCAL_SPEECH_SETTINGS;
  statusValue: SpeechStatus = READY_SPEECH;
  voiceValue: VoiceStatus = UNREADY_VOICE;
  readonly syntheses: { text: string; language: UiLanguage }[] = [];
  readonly transcriptions: { language: UiLanguage; correct: boolean; answer: Subject<TranscriptionResult> }[] = [];

  settings(): Observable<SpeechSettings> {
    return of(this.settingsValue);
  }

  status(): Observable<SpeechStatus> {
    return of(this.statusValue);
  }

  voiceStatus(): Observable<VoiceStatus> {
    return of(this.voiceValue);
  }

  synthesize(text: string, language: UiLanguage): Observable<ArrayBuffer | null> {
    this.syntheses.push({ text, language });
    return of(null);
  }

  transcribe(_wav: Blob, language: UiLanguage, correct = false): Observable<TranscriptionResult> {
    const answer = new Subject<TranscriptionResult>();
    this.transcriptions.push({ language, correct, answer });
    return answer;
  }
}
