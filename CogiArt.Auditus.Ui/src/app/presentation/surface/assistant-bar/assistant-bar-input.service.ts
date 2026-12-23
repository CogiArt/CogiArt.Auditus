// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The field of an assistant input bar: the typed or dictated text, "insert original" and sending it to the assistant. Both bars use
 * it (the bar in the pages and /bar); each provides its own, next to its own SpeechInputController, and attaches its field.
 * A message confirms an open card only when the whole field was typed or dictated by the person: a field with any foreign part (pasted,
 * dropped, brought back by undo, written by a program) never does. Text that another app's bar handed over is marked (markTakenOver):
 * until the field is empty again it never confirms either, also when its words are the person's own.
 * @param text - What the owner has typed, pasted or dictated so far
 * @param canSend - There is text and no turn runs
 * @param canInsertOriginal - The field still holds exactly what a smoothed recording put there
 */
import { afterNextRender, computed, inject, Injectable, Injector, Signal, signal } from '@angular/core';
import { KcBarDictation, KcBarFieldDirective, KcBarOrigin, KcBarTextChange } from '@cogiart/common/bar';
import { SpeechInputController } from '@cogiart/common/speech/input/speech-input.controller';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { ASSISTANT_MESSAGE_MAX_CHARS } from '../../../domain/constants/assistant.constants';
import { appendTranscript } from '../../../domain/helpers/transcript-append.helper';
import { OriginalTranscriptOffer } from '../../../domain/models/assistant/original-transcript-offer.interface';
import { holdsForeignText } from '../../bar/bar-hand-over.helper';

@Injectable()
export class AssistantBarInput {
  private readonly turns = inject(AssistantTurnService);
  private readonly speech = inject(AssistantSpeechService);
  private readonly mic = inject(SpeechInputController);
  private readonly injector = inject(Injector);
  private readonly originalOffer = signal<OriginalTranscriptOffer | null>(null);
  private field: Signal<KcBarFieldDirective | undefined> | null = null;
  private takenOver = false;

  readonly text = signal('');
  readonly canSend = computed(
    () => !this.turns.running() && this.text().trim() !== '' && this.text().trim().length <= ASSISTANT_MESSAGE_MAX_CHARS,
  );
  readonly canInsertOriginal = computed(() => !this.turns.running() && this.originalOffer()?.shown === this.text());

  attach(field: Signal<KcBarFieldDirective | undefined>): void {
    this.field = field;
  }

  focus(): void {
    this.field?.()?.focus();
  }

  markTakenOver(): void {
    this.takenOver = true;
  }

  change(change: KcBarTextChange): void {
    if (change.text === '') this.takenOver = false;
    this.text.set(change.text);
    this.mic.clearMessage();
  }

  dictated(dictation: KcBarDictation): void {
    const current = this.text();
    const shown = appendTranscript(current, dictation.text, ASSISTANT_MESSAGE_MAX_CHARS);
    this.field?.()?.adopt(shown, dictation.origin);
    this.text.set(shown);
    this.originalOffer.set(
      dictation.beforeCleanup === null
        ? null
        : { shown, original: appendTranscript(current, dictation.beforeCleanup, ASSISTANT_MESSAGE_MAX_CHARS) },
    );
    this.focusAfterRender();
  }

  insertOriginal(): void {
    const offer = this.originalOffer();
    if (offer === null || !this.canInsertOriginal()) return;
    this.field?.()?.adopt(offer.original, KcBarOrigin.DICTATED);
    this.text.set(offer.original);
    this.originalOffer.set(null);
    this.focusAfterRender();
  }

  send(): void {
    if (!this.canSend()) return;
    const question = this.text();
    const runs = this.field?.()?.takeSubmission();
    const mayConfirm = !this.takenOver && runs !== undefined && !holdsForeignText(runs);
    this.clear();
    this.mic.resetCorrection();
    this.speech.prepare();
    void this.turns.send(question, false, mayConfirm);
    this.focus();
  }

  clear(): void {
    this.takenOver = false;
    this.text.set('');
    this.originalOffer.set(null);
  }

  private focusAfterRender(): void {
    afterNextRender(() => this.focus(), { injector: this.injector });
  }
}
