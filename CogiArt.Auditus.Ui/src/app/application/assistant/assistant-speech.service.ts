// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The voice of the assistant for the rest of Auditus: a thin facade over the one SpeechOutputController of CogiArt.Common, which does
 * the reading itself (sentences, speech route, playback queue, failure texts, model hint). The facade keeps the names the consumers
 * know. It forwards the answer events of the turn service to the voice, so the answer of a prepared question is read aloud while it
 * streams in, and it maps the reading of the start greeting, of an explanation of a page and of a line of the thread to fixed keys of
 * the voice. prepare must be called synchronously in the click or key handler that sends a question (it ends old speech and opens
 * the audio); sample, speakGreeting, readExplanation and readMessage need the same click-handler rule, speakGreetingAutomatically
 * reads the greeting without a click when the browser allows it. The greeting and a line of the thread need the switch for spoken
 * replies as well as a ready voice, an explanation needs only a ready voice; a line of the thread ends when an answer begins without
 * a prepared question, the greeting and an explanation do not. Greeting, explanation and line are not answers for speech interruption.
 * @param status - What the voice route said last (ready, switch, voice); null before the first answer or when it failed
 * @param enabled - The voice is ready and the switch for spoken replies is on
 * @param refreshing - The state of the voice is being asked
 * @param speaking - A sentence is being synthesised, decoded or played
 * @param answering - Speaking an answer of the assistant, not the sample sentence and not a read text
 * @param greetingSpoken - The start greeting is being read aloud
 * @param explanationSpoken - The id of the explanation being read aloud; null while none is
 * @param messageSpoken - The key of the line of the thread being read aloud; null while none is
 * @param failureKey - i18n key of why the last spoken reply failed; null when it did not
 */
import { computed, DestroyRef, inject, Injectable } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { SpeechOutputController } from '@cogiart/common/speech/output/speech-output.controller';
import {
  EXPLANATION_READ_KEY_PREFIX,
  EXPLANATION_READ_OPTIONS,
  GREETING_READ_KEY,
  GREETING_READ_OPTIONS,
  MESSAGE_READ_KEY_PREFIX,
  MESSAGE_READ_OPTIONS,
} from '../../domain/constants/assistant-speech-read-keys.constants';
import { AssistantTurnService } from './assistant-turn.service';

@Injectable({ providedIn: 'root' })
export class AssistantSpeechService {
  private readonly output = inject(SpeechOutputController);
  private readonly turns = inject(AssistantTurnService);

  readonly status = this.output.status;
  readonly failureKey = this.output.failureKey;
  readonly refreshing = this.output.refreshing;
  readonly enabled = this.output.enabled;
  readonly speaking = this.output.speaking;
  readonly answering = this.output.answering;
  readonly greetingSpoken = computed(() => this.output.readingKey() === GREETING_READ_KEY);
  readonly explanationSpoken = computed(() => this.suffixOf(EXPLANATION_READ_KEY_PREFIX));
  readonly messageSpoken = computed(() => this.suffixOf(MESSAGE_READ_KEY_PREFIX));

  constructor() {
    this.turns.answerEvents.pipe(takeUntilDestroyed(inject(DestroyRef))).subscribe((event) => this.output.answer(event));
  }

  refresh(): void {
    this.output.refresh();
  }

  prepare(): void {
    this.output.prepare();
  }

  stop(): void {
    this.output.stop();
  }

  sample(text: string): void {
    this.output.sample(text);
  }

  speakGreeting(text: string): void {
    this.output.read(GREETING_READ_KEY, text, GREETING_READ_OPTIONS);
  }

  speakGreetingAutomatically(text: string): Promise<boolean> {
    return this.output.readAutomatically(GREETING_READ_KEY, text);
  }

  readExplanation(id: string, text: string): void {
    this.output.read(EXPLANATION_READ_KEY_PREFIX + id, text, EXPLANATION_READ_OPTIONS);
  }

  readMessage(key: string, text: string): void {
    this.output.read(MESSAGE_READ_KEY_PREFIX + key, text, MESSAGE_READ_OPTIONS);
  }

  private suffixOf(prefix: string): string | null {
    const reading = this.output.readingKey();
    return reading !== null && reading.startsWith(prefix) ? reading.slice(prefix.length) : null;
  }
}