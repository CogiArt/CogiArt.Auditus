// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { ExplanationExtrasComponent } from './explanation-extras.component';

const TEXT = 'The models of the speech recognition run on this computer.';
const EXPLANATION_ID = 'kc-speech-models';

describe('ExplanationExtrasComponent', () => {
  let fixture: ComponentFixture<ExplanationExtrasComponent>;
  let status: ReturnType<typeof signal<{ ready: boolean } | null>>;
  let spoken: ReturnType<typeof signal<string | null>>;
  let speech: { status: typeof status; explanationSpoken: typeof spoken; readExplanation: ReturnType<typeof vi.fn>; stop: ReturnType<typeof vi.fn> };

  const setup = (inputs: { topic: string | null; text: string | null; describedBy: string | null }): void => {
    status = signal<{ ready: boolean } | null>({ ready: true });
    spoken = signal<string | null>(null);
    speech = { status, explanationSpoken: spoken, readExplanation: vi.fn(), stop: vi.fn() };
    TestBed.configureTestingModule({
      imports: [ExplanationExtrasComponent, TranslateModule.forRoot()],
      providers: [{ provide: AssistantSpeechService, useValue: speech }],
    });
    fixture = TestBed.createComponent(ExplanationExtrasComponent);
    fixture.componentRef.setInput('topic', inputs.topic);
    fixture.componentRef.setInput('text', inputs.text);
    fixture.componentRef.setInput('describedBy', inputs.describedBy);
    fixture.detectChanges();
  };
  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const speaker = (): HTMLButtonElement | null => element().querySelector('.explanation-speak');
  const explain = (): HTMLButtonElement | null => element().querySelector('app-explain-button button');

  afterEach(() => TestBed.resetTestingModule());

  it('adds the speaker and the explain icon of the topic to an explanation of the library', () => {
    setup({ topic: 'speech-models', text: TEXT, describedBy: EXPLANATION_ID });

    expect(speaker()).not.toBeNull();
    expect(explain()?.getAttribute('data-topic')).toBe('speech-models');
    expect(explain()?.getAttribute('aria-describedby')).toBe(EXPLANATION_ID);
  });

  it('reads the text of the explanation aloud under the id of the explanation', () => {
    setup({ topic: 'speech-models', text: TEXT, describedBy: EXPLANATION_ID });

    speaker()?.click();

    expect(speech.readExplanation).toHaveBeenCalledWith(EXPLANATION_ID, TEXT);
  });

  it('stops the voice with the same button while this explanation is read', () => {
    setup({ topic: 'speech-models', text: TEXT, describedBy: EXPLANATION_ID });
    spoken.set(EXPLANATION_ID);
    fixture.detectChanges();

    speaker()?.click();

    expect(speech.stop).toHaveBeenCalled();
    expect(speech.readExplanation).not.toHaveBeenCalled();
  });

  it('keeps only the explain icon for the inline hint of the microphone test, which has no text to read', () => {
    setup({ topic: 'microphone', text: null, describedBy: null });

    expect(speaker()).toBeNull();
    expect(explain()?.getAttribute('data-topic')).toBe('microphone');
    expect(explain()?.hasAttribute('aria-describedby')).toBe(false);
  });

  it('shows no explain icon for a topic Distill does not know, and no speaker without a text', () => {
    setup({ topic: 'unknown-topic', text: null, describedBy: EXPLANATION_ID });

    expect(speaker()).toBeNull();
    expect(explain()).toBeNull();
  });

  it('shows no explain icon when the explanation names no topic', () => {
    setup({ topic: null, text: TEXT, describedBy: EXPLANATION_ID });

    expect(speaker()).not.toBeNull();
    expect(explain()).toBeNull();
  });
});
